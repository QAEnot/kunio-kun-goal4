package main

import (
	"bytes"
	"embed"
	"encoding/json"
	"fmt"
	"io"
	"net"
	"net/http"
	"os"
	"os/exec"
	"path/filepath"
	"runtime"
	"strings"
	"time"
)

//go:embed index.html
var assets embed.FS

func main() {
	if err := run(); err != nil {
		showError(err.Error())
	}
}
func showError(s string) {
	if runtime.GOOS == "windows" {
		exec.Command("powershell.exe", "-NoProfile", "-NonInteractive", "-Command", "Add-Type -AssemblyName System.Windows.Forms; [System.Windows.Forms.MessageBox]::Show($args[0], 'TeamForge')", s).Run()
	} else {
		fmt.Fprintln(os.Stderr, s)
	}
}
func run() error {
	dir, err := os.UserConfigDir()
	if err != nil {
		return err
	}
	dir = filepath.Join(dir, "TeamForge")
	if err = os.MkdirAll(dir, 0700); err != nil {
		return err
	}
	file := filepath.Join(dir, "project.json")
	listener, err := net.Listen("tcp4", "127.0.0.1:0")
	if err != nil {
		return err
	}
	defer listener.Close()
	addr := listener.Addr().String()
	origin := "http://" + addr
	page, _ := assets.ReadFile("index.html")
	mux := http.NewServeMux()
	server := &http.Server{Handler: http.HandlerFunc(func(w http.ResponseWriter, r *http.Request) {
		if r.Host != addr {
			http.Error(w, "Invalid host", 403)
			return
		}
		w.Header().Set("X-Content-Type-Options", "nosniff")
		w.Header().Set("Cache-Control", "no-store")
		if r.Method == "POST" && r.Header.Get("Origin") != origin {
			http.Error(w, "Invalid origin", 403)
			return
		}
		mux.ServeHTTP(w, r)
	}), ReadHeaderTimeout: 5 * time.Second, ReadTimeout: 30 * time.Second, WriteTimeout: 30 * time.Second}
	mux.HandleFunc("/", func(w http.ResponseWriter, r *http.Request) {
		if r.URL.Path != "/" || r.Method != "GET" {
			http.NotFound(w, r)
			return
		}
		w.Header().Set("Content-Type", "text/html; charset=utf-8")
		w.Header().Set("Content-Security-Policy", "default-src 'self'; script-src 'unsafe-inline'; style-src 'unsafe-inline'; img-src 'self' data: blob:; connect-src 'self'; object-src 'none'; frame-ancestors 'none'")
		w.Write(page)
	})
	mux.HandleFunc("/api/project", func(w http.ResponseWriter, r *http.Request) {
		switch r.Method {
		case "GET":
			data, e := os.ReadFile(file)
			if os.IsNotExist(e) {
				http.NotFound(w, r)
				return
			}
			if e != nil {
				http.Error(w, e.Error(), 500)
				return
			}
			w.Header().Set("Content-Type", "application/json")
			w.Write(data)
		case "POST":
			if !strings.HasPrefix(r.Header.Get("Content-Type"), "application/json") {
				http.Error(w, "Invalid content type", 415)
				return
			}
			data, e := io.ReadAll(http.MaxBytesReader(w, r.Body, 32<<20))
			if e != nil || !json.Valid(data) || !bytes.HasPrefix(bytes.TrimSpace(data), []byte("{")) {
				http.Error(w, "Invalid project", 400)
				return
			}
			tmp, e := os.CreateTemp(dir, "project-*.tmp")
			if e != nil {
				http.Error(w, e.Error(), 500)
				return
			}
			name := tmp.Name()
			defer os.Remove(name)
			_, e = tmp.Write(data)
			if e == nil {
				e = tmp.Sync()
			}
			ce := tmp.Close()
			if e == nil {
				e = ce
			}
			if e == nil {
				e = os.Rename(name, file)
			}
			if e != nil {
				http.Error(w, e.Error(), 500)
				return
			}
			w.WriteHeader(204)
		default:
			w.WriteHeader(405)
		}
	})
	mux.HandleFunc("/api/exit", func(w http.ResponseWriter, r *http.Request) {
		if r.Method != "POST" {
			w.WriteHeader(405)
			return
		}
		w.WriteHeader(204)
		go func() { time.Sleep(200 * time.Millisecond); server.Close() }()
	})
	done := make(chan error, 1)
	go func() { done <- server.Serve(listener) }()
	cmd, err := launch(origin, dir)
	if err != nil {
		server.Close()
		return err
	}
	if cmd != nil {
		go func() {
			cmd.Wait()
			server.Close()
			for _, a := range cmd.Args {
				if strings.HasPrefix(a, "--user-data-dir=") {
					os.RemoveAll(strings.TrimPrefix(a, "--user-data-dir="))
				}
			}
		}()
	}
	e := <-done
	if e == http.ErrServerClosed {
		return nil
	}
	return e
}
func launch(url, dir string) (*exec.Cmd, error) {
	if runtime.GOOS == "windows" {
		candidates := []string{}
		for _, base := range []string{os.Getenv("ProgramFiles(x86)"), os.Getenv("ProgramFiles"), os.Getenv("LOCALAPPDATA")} {
			if base != "" {
				candidates = append(candidates, filepath.Join(base, "Microsoft", "Edge", "Application", "msedge.exe"), filepath.Join(base, "Google", "Chrome", "Application", "chrome.exe"))
			}
		}
		for _, p := range candidates {
			if _, e := os.Stat(p); e == nil {
				profile, e := os.MkdirTemp(dir, "browser-")
				if e != nil {
					return nil, e
				}
				c := exec.Command(p, "--app="+url, "--user-data-dir="+profile, "--no-first-run", "--no-default-browser-check", "--disable-background-mode")
				if e = c.Start(); e == nil {
					return c, nil
				}
				os.RemoveAll(profile)
			}
		}
		c := exec.Command("rundll32.exe", "url.dll,FileProtocolHandler", url)
		return nil, c.Start()
	}
	c := exec.Command("xdg-open", url)
	return nil, c.Start()
}

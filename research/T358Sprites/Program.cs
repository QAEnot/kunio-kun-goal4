using Kunio.Nes.Oracle.T358;
using Kunio.Research.T358Sprites;

// E12.f research tool (research/notes/T358-SPRITES.md). Output is ROM-derived: write it under artifacts/ only.
//   T358Sprites <t358.nes> <out-dir> extract [--names <pack>/text/en.json]   team and super sheets + JSON
//   T358Sprites <t358.nes> <out-dir> verify <team0> <team1> <frames>         random play; static model vs uploaded tiles
//   T358Sprites <t358.nes> <out-dir> map <team0> <team1> <frames>            hack frame ids against the original's $61/$74
//   T358Sprites <t358.nes> <out-dir> probe [frames] [--teams a b]            match frames (RGB), OAM, RAM, palette dumps
//   T358Sprites <t358.nes> <out-dir> screens [menus|locker|match|pk]          E18.a: every non-game screen as PNG + TXT
if (args.Length < 3)
{
    Console.Error.WriteLine("Usage: T358Sprites <t358.nes> <out-dir> extract|verify|probe ...");
    return 2;
}
string rom = args[0], outDir = Path.GetFullPath(args[1]);
string? repo = FindRepository(outDir);
if (repo != null && !outDir.StartsWith(Path.Combine(repo, "artifacts"), StringComparison.OrdinalIgnoreCase))
{
    Console.Error.WriteLine($"Refusing to write ROM-derived files into the repository {repo} outside artifacts/.");
    return 2;
}
Directory.CreateDirectory(outDir);
byte[] file = File.ReadAllBytes(rom);
switch (args[2])
{
    case "extract":
        int na = Array.IndexOf(args, "--names");
        Extract.Run(file, outDir, na > 0 ? args[na + 1] : null);
        return 0;
    case "verify":
        return Verify.Run(file, int.Parse(args[3]), int.Parse(args[4]), int.Parse(args[5])) ? 0 : 1;
    case "map":
        Map.Run(file, int.Parse(args[3]), int.Parse(args[4]), int.Parse(args[5]));
        return 0;
    case "passes":
        if (args.Length > 3 && args[3] == "diff") Passes.Diff(file);
        else if (args.Length > 3 && args[3] == "holds") Passes.Holds(file, args.Length > 4 ? Convert.ToByte(args[4], 16) : (byte)0);
        else if (args.Length > 3 && args[3] == "control") Passes.Control(file);
        else if (args.Length > 3 && args[3] == "matrix") Passes.Matrix(file);
        else if (args.Length > 3 && args[3] == "curl") Passes.Curl(file);
        else if (args.Length > 3 && args[3] == "trick") Passes.Trick(file);
        else if (args.Length > 3 && args[3] == "threshold") Passes.Threshold(file);
        else if (args.Length > 3 && args[3] == "calls") Passes.Calls(file, Convert.ToByte(args[4], 16), int.Parse(args[5]));
        else Passes.Probe(file);
        return 0;
    case "versus":
        Versus.Run(file, outDir, Convert.ToInt32(args[3], 16), Convert.ToInt32(args[4], 16), int.Parse(args[5]), int.Parse(args[6]));
        return 0;
    case "screens":
        Screens.Run(file, outDir, args.Length > 3 ? args[3] : null);
        return 0;
    case "probe":
        int ta = Array.IndexOf(args, "--teams");
        Probe.Run(new T358Machine(file), outDir, args.Length > 3 && int.TryParse(args[3], out int n) ? n : 600,
            ta > 0 ? int.Parse(args[ta + 1]) : -1, ta > 0 ? int.Parse(args[ta + 2]) : -1);
        return 0;
    default:
        Console.Error.WriteLine("unknown command");
        return 2;
}

static string? FindRepository(string dir)
{
    for (var d = new DirectoryInfo(dir); d != null; d = d.Parent)
        if (Directory.Exists(Path.Combine(d.FullName, ".git")) || File.Exists(Path.Combine(d.FullName, ".git"))) return d.FullName;
    return null;
}

using System.Security.Cryptography;

namespace Kunio.Game.Server.Admin;

/// <summary>
/// E29.e (docs/ADMIN.md §1-2): the admin API's bearer token, the first line of its file. A missing file is created with 32 random
/// bytes in base64url (43 characters), owner-only (0600) on Linux. The token is never logged; only the file's path is.
/// </summary>
public static class AdminToken
{
    public const int MinLength = 16;

    /// <summary>Reads the token, or creates the file; false with an error when it cannot (the server does not start).</summary>
    public static bool TryLoad(string path, Action<string> log, out string token, out string error)
    {
        token = "";
        try
        {
            if (!File.Exists(path))
            {
                string fresh = Base64Url(RandomNumberGenerator.GetBytes(32));
                var options = new FileStreamOptions { Mode = FileMode.CreateNew, Access = FileAccess.Write };
                if (!OperatingSystem.IsWindows()) options.UnixCreateMode = UnixFileMode.UserRead | UnixFileMode.UserWrite;
                using (var stream = new FileStream(path, options))
                using (var writer = new StreamWriter(stream))
                    writer.WriteLine(fresh);
                log($"admin token created in {Path.GetFullPath(path)}");
            }

            string line = File.ReadAllText(path).Split('\n')[0].Trim();
            if (line.Length < MinLength)
            {
                error = $"the admin token in {path} is empty or shorter than {MinLength} characters";
                return false;
            }

            token = line;
            error = "";
            return true;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            error = $"cannot read or create the admin token file {path}: {e.Message}";
            return false;
        }
    }

    public static string Base64Url(byte[] bytes) => Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}

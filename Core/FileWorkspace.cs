using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace DeskPilot;

public sealed record FileAction(string Kind, int Source, string Name, string Folder = "", string Text = "");
public sealed record SelectedFile(int Id, string Name, long Bytes, string? Content);
public sealed record FileReceipt(string From, string To, string Digest, bool Created);

// Instance is scoped to a single explicit selection. Remote proposals use 1-based IDs only.
public sealed class FileWorkspace
{
    readonly string output;
    readonly string[] sources;
    readonly string[] digests;
    readonly List<FileReceipt> journal = [];
    public IReadOnlyList<FileReceipt> Changes => journal.AsReadOnly();
    public IReadOnlyList<SelectedFile> Files { get; }
    static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;
    static readonly HashSet<string> Allowed = new(StringComparer.OrdinalIgnoreCase)
    { ".txt", ".md", ".csv", ".json", ".pdf", ".docx", ".xlsx", ".pptx", ".jpg", ".jpeg", ".png", ".webp", ".gif", ".mp3", ".mp4", ".wav" };
    static readonly UTF8Encoding Utf8 = new(false, true);

    static void Require(bool valid, string reason)
    {
        if (!valid) throw new InvalidDataException(reason);
    }
    static void Leaf(string name)
    {
        Require(!string.IsNullOrWhiteSpace(name) && name.Length <= 160 && name == name.Trim() &&
            !name.StartsWith('.') && !name.EndsWith('.') &&
            !name.Any(c => char.IsControl(c) || "<>:\"/\\|?*".Contains(c) || char.GetUnicodeCategory(c) == System.Globalization.UnicodeCategory.Format)
            && !Regex.IsMatch(name, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant),
            "Use a plain Windows filename without paths or reserved names.");
    }
    static void CheckPath(string path)
    {
        Require(!path.StartsWith(@"\\"), "Choose a local folder.");
        for (string? p = path; p != null; p = Path.GetDirectoryName(p))
            Require(!File.GetAttributes(p).HasFlag(FileAttributes.ReparsePoint), "Links and redirected paths are unsupported.");
    }
    static string Digest(string path, CancellationToken token)
    {
        CheckPath(path);
        using var file = File.OpenRead(path);
        Require(file.Length <= 128L * 1024 * 1024, "Each file must be 128 MiB or smaller.");
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = new byte[65536];
        int n;
        while ((n = file.Read(buffer)) != 0) { token.ThrowIfCancellationRequested(); hash.AppendData(buffer, 0, n); }
        token.ThrowIfCancellationRequested();
        return Convert.ToHexString(hash.GetHashAndReset());
    }
    public FileWorkspace(string folder, IEnumerable<string> paths, bool readText, CancellationToken token)
    {
        output = Path.GetFullPath(folder);
        CheckPath(output);
        Require(Directory.Exists(output), "Choose an existing destination folder.");
        sources = paths.Select(p => Path.GetFullPath(p)).Distinct(Paths).ToArray();
        Require(sources.Length <= 40, "Select up to 40 files.");
        digests = new string[sources.Length];
        var files = new List<SelectedFile>();
        int remaining = 32000;
        for (int i = 0; i < sources.Length; i++)
        {
            var path = sources[i];
            Leaf(Path.GetFileName(path));
            var ext = Path.GetExtension(path).ToLowerInvariant();
            Require(Allowed.Contains(ext), "Choose supported documents, images or media.");
            digests[i] = Digest(path, token);
            long length = new FileInfo(path).Length;
            string? content = null;
            if (readText && ext is ".txt" or ".md")
            {
                Require(length <= remaining, "Selected text exceeds 32,000 UTF-8 bytes. Select fewer documents.");
                using var input = File.OpenRead(path);
                var bytes = new byte[(int)length];
                input.ReadExactly(bytes);
                Require(input.ReadByte() == -1 && Convert.ToHexString(SHA256.HashData(bytes)) == digests[i], "Text changed while reading.");
                content = Utf8.GetString(bytes).TrimStart('\uFEFF');
                Require(!content.Contains('\0'), "Expected plain UTF-8 text.");
                remaining -= bytes.Length;
            }
            files.Add(new(i + 1, Path.GetFileName(path), length, content));
        }
        Files = files.AsReadOnly();
    }
    string Destination(FileAction a) => Path.Combine(output, a.Folder, a.Name);
    static void Available(string path)
    {
        Require(!Path.Exists(path), "Destination already exists. Choose a new name.");
    }
    public string Preview(IReadOnlyList<FileAction> actions, CancellationToken token)
    {
        Require(actions.Count is > 0 and <= 40, "A plan needs 1–40 operations.");
        CheckPath(output);
        var targets = new HashSet<string>(Paths);
        var used = new HashSet<int>();
        var folders = new HashSet<string>(Paths);
        var details = new StringBuilder();
        var drafts = new StringBuilder();
        foreach (var a in actions)
        {
            token.ThrowIfCancellationRequested();
            if (a is null || a.Folder is null || a.Text is null) throw new InvalidDataException("Incomplete proposal.");
            Leaf(a.Name);
            if (a.Folder.Length > 0)
            {
                Leaf(a.Folder);
                var sub = Path.Combine(output, a.Folder);
                folders.Add(sub);
                if (Path.Exists(sub)) { CheckPath(sub); Require(Directory.Exists(sub), "A file occupies the destination folder."); }
            }
            var path = Destination(a);
            Require(targets.Add(path), "Duplicate destination.");
            Available(path);
            if (a.Kind == "write")
            {
                Require(a.Source == 0 && Path.GetExtension(a.Name).ToLowerInvariant() is ".txt" or ".md" &&
                    a.Text.Length is > 0 and <= 100000 && !a.Text.Contains('\0'), "Drafts require new .txt or .md files containing plain text.");
                details.AppendLine($"CREATE  {path}");
                drafts.AppendLine($"Draft · {a.Name}").AppendLine(a.Text).AppendLine();
            }
            else
            {
                Require(a.Kind is "copy" or "move" && a.Text.Length == 0 && a.Source >= 1 && a.Source <= sources.Length && used.Add(a.Source), "Invalid or repeated file reference.");
                string source = sources[a.Source - 1];
                Require(Paths.Equals(Path.GetExtension(source), Path.GetExtension(path)), "A change of file type is not allowed.");
                if (a.Kind == "move") Require(Paths.Equals(Path.GetPathRoot(source), Path.GetPathRoot(path)), "Move within one drive or use Copy.");
                Require(Digest(source, token) == digests[a.Source - 1], "Source changed. Prepare a fresh preview.");
                details.AppendLine($"{a.Kind.ToUpperInvariant()}  {source}").AppendLine($"    →  {path}");
            }
        }
        Require(!targets.Overlaps(folders), "A destination conflicts with a folder.");
        if (drafts.Length > 0) details.AppendLine().AppendLine("── Document contents · review before applying ──").Append(drafts);
        return details.ToString();
    }
    bool applied;
    public void Apply(IReadOnlyList<FileAction> reviewed, CancellationToken token)
    {
        Require(!applied, "This plan has already run.");
        var plan = reviewed.ToArray();
        Preview(plan, token);
        applied = true;
        foreach (var a in plan)
        {
            token.ThrowIfCancellationRequested();
            var dest = Destination(a);
            var parent = Path.GetDirectoryName(dest)!;
            CheckPath(output);
            Directory.CreateDirectory(parent);
            CheckPath(parent);
            Available(dest);
            var source = a.Source == 0 ? "" : sources[a.Source - 1];
            var digest = a.Source == 0 ? Convert.ToHexString(SHA256.HashData(Utf8.GetBytes(a.Text))) : digests[a.Source - 1];
            if (a.Source != 0) Require(Digest(source, token) == digest, "Source changed during execution.");
            if (a.Kind == "move")
            {
                token.ThrowIfCancellationRequested();
                File.Move(source, dest, false);
            }
            else
            {
                var temp = Path.Combine(parent, ".deskpilot-" + Guid.NewGuid().ToString("N") + ".tmp");
                bool staged = false;
                try
                {
                    if (a.Kind == "write")
                    {
                        using var sink = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None);
                        staged = true;
                        sink.Write(Utf8.GetBytes(a.Text));
                    }
                    else
                    {
                        // Preserve Windows file metadata, including downloaded-file zone information.
                        File.Copy(source, temp, false);
                        staged = true;
                    }
                    Require(Digest(temp, token) == digest, "Staged content differs from the reviewed source.");
                    CheckPath(parent);
                    token.ThrowIfCancellationRequested();
                    File.Move(temp, dest, false);
                    staged = false;
                }
                finally
                {
                    if (staged && File.Exists(temp))
                    {
                        CheckPath(temp);
                        File.Delete(temp);
                    }
                }
            }
            journal.Add(new(source, dest, digest, a.Kind != "move"));
            Require(Digest(dest, token) == digest, "Output changed. Inspect the destination.");
        }
    }
    public void Undo(CancellationToken token)
    {
        while (journal.Count > 0)
        {
            var r = journal[^1];
            Require(Digest(r.To, token) == r.Digest, "Output changed. Undo stopped to preserve edits.");
            var restore = r.Created ? Path.Combine(output, "DeskPilot Recovery", Guid.NewGuid().ToString("N") + "-" + Path.GetFileName(r.To)) : r.From;
            var parent = Path.GetDirectoryName(restore)!;
            if (r.Created) Directory.CreateDirectory(parent);
            CheckPath(parent);
            Available(restore);
            token.ThrowIfCancellationRequested();
            File.Move(r.To, restore, false);
            journal.RemoveAt(journal.Count - 1);
        }
    }
}

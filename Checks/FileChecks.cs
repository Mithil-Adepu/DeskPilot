using DeskPilot;
static class FileChecks
{
    static void Block(Action action)
    {
        try { action(); throw new Exception("Unsafe file operation accepted"); }
        catch (InvalidDataException) { }
    }
    public static void Run()
    {
        var root = Directory.CreateTempSubdirectory("DeskPilot-files-").FullName;
        try
        {
            string P(string leaf) => Path.Combine(root, leaf);
            File.WriteAllText(P("a.txt"), "Original");
            File.WriteAllText(P("b.md"), "Résumé\n第二行");
            FileWorkspace Scope(bool read = false) => new(root, [P("a.txt"), P("b.md")], read, default);
            var f = Scope();
            if (f.Files.Any(v => v.Content != null) || Scope(true).Files[1].Content != "Résumé\n第二行") throw new Exception("Text scoping");
            var move = new FileAction("move", 1, "new.txt", "Archive");
            var copy = new FileAction("copy", 2, "copy.md");
            var note = new FileAction("write", 0, "notes.txt", "", "A\nB");
            foreach (var name in new[] { "../bad.txt", "C:\\bad.txt", "a.txt", "com1.txt", "notes.txt:other", "fake.exe", "name. ", "a\u202E.txt" })
                Block(() => f.Preview([move with { Name = name, Folder = "" }], default));
            Block(() => f.Preview([copy with { Folder = ".." }], default));
            Block(() => f.Preview([copy with { Source = 7 }], default));
            Block(() => f.Preview([note, note], default));
            Block(() => f.Preview([move with { Kind = "delete" }], default));
            if (!OperatingSystem.IsWindows())
            {
                Directory.CreateSymbolicLink(P("redirect"), root);
                Block(() => f.Preview([move with { Folder = "redirect" }], default));
                Directory.Delete(P("redirect"));
            }
            FileAction[] plan = [move, copy, note];
            var preview = f.Preview([note, move, copy], default);
            if (preview.IndexOf("COPY", StringComparison.Ordinal) > preview.IndexOf("A\nB", StringComparison.Ordinal)) throw new Exception("Operation hidden by draft");
            f.Preview(plan, default);
            File.WriteAllText(P("notes.txt"), "conflict");
            Block(() => f.Apply(plan, default));
            if (!File.Exists(P("a.txt"))) throw new Exception("Partial preflight");
            File.Delete(P("notes.txt"));
            f.Apply(plan, default);
            if (f.Changes.Count != 3 || File.Exists(P("a.txt")) || File.ReadAllText(P("notes.txt")) != "A\nB") throw new Exception("Plan failed");
            Block(() => f.Apply(plan, default));
            File.WriteAllText(P("notes.txt"), "user edit");
            Block(() => f.Undo(default));
            File.WriteAllText(P("notes.txt"), "A\nB");
            f.Undo(default);
            if (f.Changes.Count != 0 || File.ReadAllText(P("a.txt")) != "Original" || Directory.GetFiles(P("DeskPilot Recovery")).Length != 2) throw new Exception("Undo failed");
            var conflict = Scope();
            conflict.Apply([move], default);
            File.WriteAllText(P("a.txt"), "new user file");
            Block(() => conflict.Undo(default));
            if (File.ReadAllText(P("a.txt")) != "new user file" || conflict.Changes.Count != 1) throw new Exception("Undo conflict");
            File.Delete(P("a.txt"));
            conflict.Undo(default);
            var stale = Scope();
            File.WriteAllText(P("a.txt"), "Modified");
            Block(() => stale.Apply(plan, default));
            try { Scope().Apply([move], new CancellationToken(true)); throw new Exception("Cancellation lost"); } catch (OperationCanceledException) { }
            Console.WriteLine("File selection, traversal, link rejection, conflicts, edits, Unicode, undo and cancellation passed");
        }
        finally { Directory.Delete(root, true); }
    }
}

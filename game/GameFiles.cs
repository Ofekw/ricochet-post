using static RicochetPost.Sheets;

namespace RicochetPost;

public sealed class GameFiles
{
    private readonly Dictionary<string, string> folders = [];
    public bool IsStandalone => folders.Count == 0;

    private GameFiles() { }

    public static GameFiles Open(string[] args)
    {
        var files = new GameFiles();
        if (args.Length == 0) return files;

        for (int i = 0; i < args.Length; i += 2)
        {
            var game = Array.Find(Game.All, g => g.Option == args[i]);
            if (game.Id is null || i + 1 >= args.Length || string.IsNullOrWhiteSpace(args[i + 1]))
                throw new ArgumentException($"Expected --soldat <folder> --jj2 <folder>, got {args[i]}.");
            if (!files.folders.TryAdd(game.Id, Path.GetFullPath(args[i + 1])))
                throw new ArgumentException($"Duplicate {args[i]} folder.");
        }

        foreach (var game in Game.All)
        {
            if (!files.folders.ContainsKey(game.Id))
                throw new ArgumentException($"Missing {game.Title}. Supply {game.Option} <folder>.");
        }
        foreach (var game in Game.All) files.Require(game, game.Marker);
        // The mixer can be unavailable, but an explicit private source must still be complete.
        foreach (var cue in Cue.All) files.Require(cue.Game, cue.File);
        return files;
    }

    public string Require(GameRow game, string relative)
    {
        if (IsStandalone) throw new InvalidOperationException($"Standalone content cannot depend on {relative}.");
        string path = Path.Combine(folders[game.Id], relative);
        if (!File.Exists(path))
            throw new FileNotFoundException($"{game.Title} needs {relative} in {folders[game.Id]}.", path);
        return path;
    }
}

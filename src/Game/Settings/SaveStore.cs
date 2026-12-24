using System.Threading.Tasks;
using Godot;
using InkDeep.Core.Saves;

namespace InkDeep.Game.Settings;

/// <summary>Reads and writes the save file in the user directory (format: Core <see cref="SaveCodec"/>).</summary>
public static class SaveStore
{
    const string Path = "user://save.json", Temp = "user://save.tmp";

    public static string GlobalPath => ProjectSettings.GlobalizePath(Path);

    /// <summary>The save on disk, or a fresh one if there is none or it can't be read (the bad file is kept aside).</summary>
    public static SaveFile Load()
    {
        LastLoadFailed = false;
        // (Closed in the middle of the rename: the new save is still under its temporary name.)
        string path = FileAccess.FileExists(Path) ? Path : Temp;
        if (!FileAccess.FileExists(path)) return new SaveFile();
        using var file = FileAccess.Open(path, FileAccess.ModeFlags.Read);
        string json = file?.GetAsText() ?? "";
        try
        {
            return SaveCodec.Deserialize(json);
        }
        catch (SaveException e)
        {
            GD.PushWarning($"Save could not be read ({e.Message}); starting a fresh profile. The old file is kept as save.bad.json");
            DirAccess.CopyAbsolute(GlobalPath, ProjectSettings.GlobalizePath("user://save.bad.json"));
            LastLoadFailed = true;
            return new SaveFile();
        }
    }

    /// <summary>Writes the save atomically: to a temporary file first, then renamed over the old one.</summary>
    public static void Write(SaveFile save)
    {
        WriteLater(save);
        _writing.Wait();
    }

    /// <summary>(0.427.0) As <see cref="Write"/>, the file written on a worker, each after the one before it: play goes on.</summary>
    public static void WriteLater(SaveFile save)
    {
        string json = SaveCodec.Serialize(save);
        _writing = _writing.ContinueWith(_ =>
        {
            using (var file = FileAccess.Open(Temp, FileAccess.ModeFlags.Write))
            {
                if (file is null || !file.StoreString(json)) return;
            }
            DirAccess.RenameAbsolute(ProjectSettings.GlobalizePath(Temp), GlobalPath);
        }, TaskScheduler.Default);
    }

    static Task _writing = Task.CompletedTask;

    /// <summary>Whether a save existed but could not be read at the last load (a fresh profile was started).</summary>
    public static bool LastLoadFailed { get; private set; }
}

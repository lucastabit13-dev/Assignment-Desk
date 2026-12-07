using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class AssignmentPreset
{
    public string Id { get; set; }
    public string Name { get; set; }
    public bool ComputerUse { get; set; }
    public bool Humanize { get; set; }
    public string Instructions { get; set; }

    public override string ToString()
    {
        return Name;
    }
}

internal sealed class PresetStore
{
    internal const int NameLimit = 64;
    private readonly string path;
    private readonly JavaScriptSerializer serializer = new JavaScriptSerializer { MaxJsonLength = int.MaxValue };

    internal PresetStore(string directory)
    {
        path = Path.Combine(directory, "presets.json");
    }

    internal List<AssignmentPreset> Load()
    {
        return WithLock(Read);
    }

    internal List<AssignmentPreset> Save(AssignmentPreset preset)
    {
        return WithLock(() =>
        {
            var presets = Read();
            preset.Name = (preset.Name ?? "").Trim();
            if (preset.Name.Length == 0 || preset.Name.Length > NameLimit)
                throw new InvalidOperationException("Enter a preset name with 1 to 64 characters.");
            if (presets.Exists(item => item.Id != preset.Id &&
                    String.Equals(item.Name, preset.Name, StringComparison.OrdinalIgnoreCase)))
                throw new InvalidOperationException("A preset already uses that name. Choose another name.");

            if (String.IsNullOrEmpty(preset.Id))
            {
                preset.Id = Guid.NewGuid().ToString("N");
                presets.Add(preset);
            }
            else
            {
                int index = presets.FindIndex(item => item.Id == preset.Id);
                if (index < 0)
                    throw new InvalidOperationException("This preset was removed. Reopen Presets to refresh the list.");
                presets[index] = preset;
            }
            Sort(presets);
            Write(presets);
            return presets;
        });
    }

    internal List<AssignmentPreset> Delete(string id)
    {
        return WithLock(() =>
        {
            var presets = Read();
            if (presets.RemoveAll(item => item.Id == id) > 0)
                Write(presets);
            return presets;
        });
    }

    private List<AssignmentPreset> Read()
    {
        string json;
        try { json = File.ReadAllText(path); }
        catch (FileNotFoundException) { return new List<AssignmentPreset>(); }
        catch (DirectoryNotFoundException) { return new List<AssignmentPreset>(); }

        List<AssignmentPreset> presets;
        try { presets = serializer.Deserialize<List<AssignmentPreset>>(json); }
        catch (ArgumentException ex) { throw new IOException("The saved presets file could not be read.", ex); }
        catch (InvalidOperationException ex) { throw new IOException("The saved presets file could not be read.", ex); }

        var ids = new HashSet<string>(StringComparer.Ordinal);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (presets == null || presets.Exists(item => item == null || String.IsNullOrWhiteSpace(item.Id) ||
                String.IsNullOrWhiteSpace(item.Name) || !ids.Add(item.Id) || !names.Add(item.Name)))
            throw new IOException("The saved presets file contains invalid entries.");
        Sort(presets);
        return presets;
    }

    private void Write(List<AssignmentPreset> presets)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(pending, serializer.Serialize(presets));
            if (File.Exists(path))
                File.Replace(pending, path, null);
            else
                File.Move(pending, path);
        }
        finally
        {
            if (File.Exists(pending))
                File.Delete(pending);
        }
    }

    private static void Sort(List<AssignmentPreset> presets)
    {
        presets.Sort((left, right) => StringComparer.CurrentCultureIgnoreCase.Compare(left.Name, right.Name));
    }

    private static List<AssignmentPreset> WithLock(Func<List<AssignmentPreset>> operation)
    {
        using (var gate = new Mutex(false, @"Local\AssignmentDeskPresetStore"))
        {
            bool entered;
            try { entered = gate.WaitOne(TimeSpan.FromSeconds(2)); }
            catch (AbandonedMutexException) { entered = true; }
            if (!entered)
                throw new IOException("Another window is saving presets. Try again in a moment.");
            try { return operation(); }
            finally { gate.ReleaseMutex(); }
        }
    }
}

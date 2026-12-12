using System.Text.Json;

namespace GafiDeadzone.Core;

public sealed class ProfileStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    public ProfileStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GafiDeadzone",
            "profiles.json");
    }

    public string FilePath { get; }

    public List<DeadzoneProfile> Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return [DeadzoneProfile.CreateDefault()];

            var json = File.ReadAllText(FilePath);
            var profiles = JsonSerializer.Deserialize<List<DeadzoneProfile>>(json, JsonOptions);
            return profiles is { Count: > 0 }
                ? profiles.Select(Normalize).ToList()
                : [DeadzoneProfile.CreateDefault()];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return [DeadzoneProfile.CreateDefault()];
        }
    }

    public void Save(IEnumerable<DeadzoneProfile> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);

        var directory = Path.GetDirectoryName(FilePath)
            ?? throw new InvalidOperationException("The profile path has no parent directory.");

        Directory.CreateDirectory(directory);
        var json = JsonSerializer.Serialize(profiles.Select(Normalize).ToList(), JsonOptions);
        var temporaryPath = FilePath + ".tmp";
        File.WriteAllText(temporaryPath, json);
        File.Move(temporaryPath, FilePath, overwrite: true);
    }

    public DeadzoneProfile Import(string path)
    {
        var json = File.ReadAllText(path);
        var profile = JsonSerializer.Deserialize<DeadzoneProfile>(json, JsonOptions)
            ?? throw new InvalidDataException("The selected file does not contain a valid profile.");

        return Normalize(profile);
    }

    public void Export(DeadzoneProfile profile, string path)
    {
        ArgumentNullException.ThrowIfNull(profile);
        File.WriteAllText(path, JsonSerializer.Serialize(Normalize(profile), JsonOptions));
    }

    private static DeadzoneProfile Normalize(DeadzoneProfile profile)
    {
        var name = string.IsNullOrWhiteSpace(profile.Name) ? "Imported profile" : profile.Name.Trim();

        return profile with
        {
            Name = name,
            LeftStick = (profile.LeftStick ?? new StickSettings()).Validate(),
            RightStick = (profile.RightStick ?? new StickSettings()).Validate()
        };
    }
}

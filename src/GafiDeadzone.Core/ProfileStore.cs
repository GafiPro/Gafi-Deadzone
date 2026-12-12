using System.Text.Json;
using System.Text.Json.Serialization;

namespace GafiDeadzone.Core;

/// <summary>
/// Reads and writes local deadzone profiles. Current storage uses a versioned
/// document while still accepting the original unversioned JSON array.
/// </summary>
public sealed class ProfileStore
{
    private const int CurrentSchemaVersion = 1;
    private const long MaximumProfileFileBytes = 1_048_576;

    private static readonly JsonSerializerOptions JsonOptions = CreateJsonOptions();

    public ProfileStore(string? filePath = null)
    {
        FilePath = filePath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            "GafiDeadzone",
            "profiles.json");
    }

    public string FilePath { get; }

    /// <summary>
    /// Contains the last recoverable load error, if settings had to fall back
    /// to the default profile. Save and import errors are still thrown to callers.
    /// </summary>
    public string? LastLoadErrorMessage { get; private set; }

    public List<DeadzoneProfile> Load()
    {
        try
        {
            if (!File.Exists(FilePath))
            {
                LastLoadErrorMessage = null;
                return [DeadzoneProfile.CreateDefault()];
            }

            var bytes = ReadBoundedFile(FilePath);
            using var document = JsonDocument.Parse(bytes);
            var profiles = ReadProfilesDocument(document.RootElement);
            LastLoadErrorMessage = null;
            return NormalizeProfiles(profiles);
        }
        catch (Exception ex) when (IsRecoverableStorageException(ex))
        {
            // Loading settings must not prevent the application from starting,
            // but the UI can report why the fallback profile was selected.
            LastLoadErrorMessage = ex.Message;
            return [DeadzoneProfile.CreateDefault()];
        }
    }

    public void Save(IEnumerable<DeadzoneProfile?> profiles)
    {
        ArgumentNullException.ThrowIfNull(profiles);

        var normalizedProfiles = NormalizeProfiles(profiles);
        var document = new ProfilesDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Profiles = normalizedProfiles
        };

        WriteAtomically(FilePath, JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions));
    }

    public DeadzoneProfile Import(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var bytes = ReadBoundedFile(path);
        using var document = JsonDocument.Parse(bytes);
        var root = document.RootElement;

        DeadzoneProfile? profile;

        if (root.ValueKind != JsonValueKind.Object)
        {
            throw new InvalidDataException("A profile file must contain a JSON object.");
        }

        if (TryGetPropertyIgnoreCase(root, "schemaVersion", out var schemaVersion))
        {
            EnsureSupportedSchema(schemaVersion);

            if (!TryGetPropertyIgnoreCase(root, "profile", out var profileElement))
            {
                throw new InvalidDataException("The profile document does not contain a profile.");
            }

            profile = profileElement.Deserialize<DeadzoneProfile>(JsonOptions);
        }
        else
        {
            // Backwards compatibility with the first release, which exported
            // a single DeadzoneProfile object without a document envelope.
            profile = root.Deserialize<DeadzoneProfile>(JsonOptions);
        }

        if (profile is null)
        {
            throw new InvalidDataException("The selected file does not contain a valid profile.");
        }

        return Normalize(profile);
    }

    public void Export(DeadzoneProfile profile, string path)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentException.ThrowIfNullOrWhiteSpace(path);

        var document = new ProfileExportDocument
        {
            SchemaVersion = CurrentSchemaVersion,
            Profile = Normalize(profile)
        };

        WriteAtomically(path, JsonSerializer.SerializeToUtf8Bytes(document, JsonOptions));
    }

    private static JsonSerializerOptions CreateJsonOptions()
    {
        var options = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            WriteIndented = true,
            MaxDepth = 16
        };
        options.Converters.Add(new JsonStringEnumConverter(JsonNamingPolicy.CamelCase));
        return options;
    }

    private static List<DeadzoneProfile?> ReadProfilesDocument(JsonElement root)
    {
        if (root.ValueKind == JsonValueKind.Array)
        {
            // Original v0 format: a raw JSON array of profile objects.
            return root.Deserialize<List<DeadzoneProfile?>>(JsonOptions) ?? [];
        }

        if (root.ValueKind != JsonValueKind.Object ||
            !TryGetPropertyIgnoreCase(root, "schemaVersion", out var schemaVersion))
        {
            throw new InvalidDataException("The profile file has an unsupported format.");
        }

        EnsureSupportedSchema(schemaVersion);

        if (!TryGetPropertyIgnoreCase(root, "profiles", out var profilesElement) ||
            profilesElement.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("The profile document does not contain a profiles array.");
        }

        return profilesElement.Deserialize<List<DeadzoneProfile?>>(JsonOptions) ?? [];
    }

    private static bool TryGetPropertyIgnoreCase(JsonElement element, string propertyName, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, propertyName, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }

        value = default;
        return false;
    }

    private static void EnsureSupportedSchema(JsonElement schemaVersion)
    {
        if (schemaVersion.ValueKind != JsonValueKind.Number ||
            !schemaVersion.TryGetInt32(out var version) ||
            version != CurrentSchemaVersion)
        {
            throw new InvalidDataException("The profile file uses an unsupported schema version.");
        }
    }

    private static List<DeadzoneProfile> NormalizeProfiles(IEnumerable<DeadzoneProfile?> profiles)
    {
        var sourceProfiles = profiles.Where(profile => profile is not null).ToArray();
        var reservedNames = sourceProfiles
            .Select(profile => Normalize(profile!).Name)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var result = new List<DeadzoneProfile>();
        var usedNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var candidate in sourceProfiles)
        {
            if (candidate is null)
            {
                continue;
            }

            var normalized = Normalize(candidate);
            var uniqueName = MakeUniqueName(normalized.Name, usedNames, reservedNames);
            result.Add(normalized with { Name = uniqueName });
            usedNames.Add(uniqueName);
        }

        return result.Count > 0 ? result : [DeadzoneProfile.CreateDefault()];
    }

    private static DeadzoneProfile Normalize(DeadzoneProfile profile)
    {
        var rawName = profile.Name ?? string.Empty;
        var cleanName = new string(rawName
            .Where(character => !char.IsControl(character))
            .ToArray())
            .Trim();

        if (cleanName.Length > 48)
        {
            cleanName = cleanName[..48].TrimEnd();
        }

        if (string.IsNullOrWhiteSpace(cleanName))
        {
            cleanName = "Imported profile";
        }

        return profile with
        {
            Name = cleanName,
            LeftStick = (profile.LeftStick ?? new StickSettings()).Validate(),
            RightStick = (profile.RightStick ?? new StickSettings()).Validate()
        };
    }

    private static string MakeUniqueName(string originalName, HashSet<string> usedNames, HashSet<string> reservedNames)
    {
        if (!usedNames.Contains(originalName))
        {
            return originalName;
        }

        for (var suffix = 2; suffix < 10_000; suffix++)
        {
            var candidate = $"{originalName} ({suffix})";
            if (!usedNames.Contains(candidate) && !reservedNames.Contains(candidate))
            {
                return candidate;
            }
        }

        throw new InvalidDataException("The profile file contains too many duplicate names.");
    }

    private static byte[] ReadBoundedFile(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);

        if (stream.Length > MaximumProfileFileBytes)
        {
            throw new InvalidDataException("The selected profile file is too large.");
        }

        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }

    private static void WriteAtomically(string path, byte[] bytes)
    {
        var fullPath = Path.GetFullPath(path);
        var directory = Path.GetDirectoryName(fullPath)
            ?? throw new InvalidOperationException("The profile path has no parent directory.");

        Directory.CreateDirectory(directory);

        var temporaryPath = Path.Combine(
            directory,
            $".{Path.GetFileName(fullPath)}.{Guid.NewGuid():N}.tmp");

        try
        {
            using (var stream = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 4096,
                options: FileOptions.WriteThrough))
            {
                stream.Write(bytes);
                stream.Flush(flushToDisk: true);
            }

            // The temporary file is created beside the destination, keeping
            // replacement on the same volume.
            File.Move(temporaryPath, fullPath, overwrite: true);
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    private static bool IsRecoverableStorageException(Exception exception) =>
        exception is IOException or UnauthorizedAccessException or JsonException or
            InvalidDataException or ArgumentException or OverflowException;

    private sealed class ProfilesDocument
    {
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;
        public List<DeadzoneProfile> Profiles { get; init; } = [];
    }

    private sealed class ProfileExportDocument
    {
        public int SchemaVersion { get; init; } = CurrentSchemaVersion;
        public DeadzoneProfile Profile { get; init; } = DeadzoneProfile.CreateDefault();
    }
}

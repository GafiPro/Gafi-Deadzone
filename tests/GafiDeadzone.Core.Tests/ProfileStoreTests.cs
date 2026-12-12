using GafiDeadzone.Core;
using Xunit;

namespace GafiDeadzone.Core.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("GafiDeadzoneTests").FullName;

    [Fact]
    public void SaveAndLoad_UsesVersionedDocument()
    {
        var path = Path.Combine(_directory, "profiles.json");
        var store = new ProfileStore(path);
        var profiles = new[]
        {
            DeadzoneProfile.CreateDefault(),
            new DeadzoneProfile
            {
                Name = "Rocket League",
                LeftStick = new StickSettings { Mode = DeadzoneMode.CircleToSquare, Deadzone = 0.11f },
                RightStick = new StickSettings { Mode = DeadzoneMode.Square, Deadzone = 0.07f }
            }
        };

        store.Save(profiles);
        var json = File.ReadAllText(path);
        var loaded = store.Load();

        Assert.Contains("\"schemaVersion\": 1", json);
        Assert.Equal(2, loaded.Count);
        Assert.Equal("Default", loaded[0].Name);
        Assert.Equal("Rocket League", loaded[1].Name);
        Assert.Equal(0.11f, loaded[1].LeftStick.Deadzone);
    }

    [Fact]
    public void Load_MigratesLegacyArrayAndSanitizesInvalidValues()
    {
        var path = Path.Combine(_directory, "legacy.json");
        File.WriteAllText(path, """
        [
          null,
          {
            "Name": "  Legacy profile  ",
            "LeftStick": { "Mode": 99, "Deadzone": 3.0 },
            "RightStick": { "Mode": 1, "Deadzone": -2.0 }
          }
        ]
        """);

        var profiles = new ProfileStore(path).Load();

        Assert.Single(profiles);
        Assert.Equal("Legacy profile", profiles[0].Name);
        Assert.Equal(DeadzoneMode.Square, profiles[0].LeftStick.Mode);
        Assert.Equal(0.5f, profiles[0].LeftStick.Deadzone);
        Assert.Equal(0f, profiles[0].RightStick.Deadzone);
    }

    [Fact]
    public void Load_RenamesDuplicateProfilesWithoutDroppingThem()
    {
        var path = Path.Combine(_directory, "duplicates.json");
        File.WriteAllText(path, """
        [
          { "Name": "Rocket League" },
          { "Name": "rocket league" },
          { "Name": "Rocket League (2)" }
        ]
        """);

        var profiles = new ProfileStore(path).Load();

        Assert.Equal(3, profiles.Count);
        Assert.Equal("Rocket League", profiles[0].Name);
        Assert.Equal("rocket league (3)", profiles[1].Name);
        Assert.Equal("Rocket League (2)", profiles[2].Name);
    }

    [Fact]
    public void Load_CorruptJsonFallsBackToDefaultProfile()
    {
        var path = Path.Combine(_directory, "broken.json");
        File.WriteAllText(path, "{ this is not valid json");

        var profiles = new ProfileStore(path).Load();

        Assert.Single(profiles);
        Assert.Equal("Default", profiles[0].Name);
    }

    [Fact]
    public void ExportAndImport_UseVersionedSingleProfileDocument()
    {
        var path = Path.Combine(_directory, "export.json");
        var original = DeadzoneProfile.CreateDefault() with { Name = "Competitive" };
        var store = new ProfileStore(Path.Combine(_directory, "profiles.json"));

        store.Export(original, path);
        var imported = store.Import(path);

        Assert.Equal(original, imported);
    }

    [Fact]
    public void Import_StillAcceptsLegacySingleProfileObject()
    {
        var path = Path.Combine(_directory, "legacy-export.json");
        File.WriteAllText(path, """
        {
          "Name": "Old Export",
          "LeftStick": { "Mode": 1, "Deadzone": 0.1 },
          "RightStick": { "Mode": 1, "Deadzone": 0.1 }
        }
        """);

        var imported = new ProfileStore().Import(path);

        Assert.Equal("Old Export", imported.Name);
        Assert.Equal(0.1f, imported.LeftStick.Deadzone);
    }

    [Fact]
    public void Import_RecognizesSchemaEnvelopeKeysCaseInsensitively()
    {
        var path = Path.Combine(_directory, "uppercase-envelope.json");
        File.WriteAllText(path, """
        {
          "SCHEMAVERSION": 1,
          "PROFILE": {
            "NAME": "Case Insensitive",
            "LEFTSTICK": { "MODE": "square", "DEADZONE": 0.12 },
            "RIGHTSTICK": { "MODE": "circular", "DEADZONE": 0.09 }
          }
        }
        """);

        var imported = new ProfileStore().Import(path);

        Assert.Equal("Case Insensitive", imported.Name);
        Assert.Equal(DeadzoneMode.Square, imported.LeftStick.Mode);
        Assert.Equal(0.12f, imported.LeftStick.Deadzone);
        Assert.Equal(DeadzoneMode.Circular, imported.RightStick.Mode);
    }

    [Fact]
    public void Import_RejectsUnsupportedSchemaVersion()
    {
        var path = Path.Combine(_directory, "future.json");
        File.WriteAllText(path, """{"schemaVersion": 99, "profile": {"Name": "Future"}}""");

        Assert.Throws<InvalidDataException>(() => new ProfileStore().Import(path));
    }

    [Fact]
    public void Import_RejectsOversizedFiles()
    {
        var path = Path.Combine(_directory, "large.json");
        using (var stream = File.Create(path))
        {
            stream.SetLength(1_048_577);
        }

        Assert.Throws<InvalidDataException>(() => new ProfileStore().Import(path));
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_directory, recursive: true);
        }
        catch (IOException)
        {
            // Best-effort cleanup of a temporary test directory.
        }
        catch (UnauthorizedAccessException)
        {
            // Best-effort cleanup of a temporary test directory.
        }
    }
}

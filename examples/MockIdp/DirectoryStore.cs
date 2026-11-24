#nullable enable

using System.Text.Json;

namespace MockIdp;

/// <summary>
/// JSON file storage for the IdP directory. All access goes through <see cref="RunAsync{T}"/>, which
/// serializes callers (one action at a time, including the SCIM calls it makes) and saves atomically.
/// </summary>
public sealed class DirectoryStore
{
    private static readonly JsonSerializerOptions fileJson = new(JsonSerializerDefaults.Web) { WriteIndented = true };

    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly string path;
    private readonly MockIdpConfig seed;
    private DirectoryState? state;

    public DirectoryStore(IConfiguration configuration, IHostEnvironment environment)
    {
        var section = configuration.GetSection("MockIdp");
        path = Path.GetFullPath(Path.Combine(environment.ContentRootPath, section["StoragePath"] is { Length: > 0 } p ? p : Path.Combine("App_Data", "mockidp.json")));
        seed = new MockIdpConfig
        {
            ScimBaseUrl = section["ScimBaseUrl"],
            Token = section["Token"],
            Profile = section["Profile"],
        };
    }

    public string FilePath => path;

    public async Task<T> RunAsync<T>(Func<DirectoryState, Task<T>> action, bool save = true)
    {
        await gate.WaitAsync();
        try
        {
            state ??= Load();
            var result = await action(state);
            if (save)
            {
                Save(state);
            }
            return result;
        }
        finally
        {
            gate.Release();
        }
    }

    public Task<T> ReadAsync<T>(Func<DirectoryState, T> read) => RunAsync(s => Task.FromResult(read(s)), save: false);

    private DirectoryState Load()
    {
        var loaded = File.Exists(path)
            ? JsonSerializer.Deserialize<DirectoryState>(File.ReadAllText(path), fileJson) ?? new DirectoryState()
            : new DirectoryState();

        // Configuration (appsettings, MockIdp__* environment variables) fills only what the file lacks
        var config = loaded.Config;
        if (string.IsNullOrWhiteSpace(config.ScimBaseUrl))
        {
            config.ScimBaseUrl = seed.ScimBaseUrl;
        }
        if (string.IsNullOrEmpty(config.Token))
        {
            config.Token = seed.Token;
        }
        if (!Profiles.IsValid(config.Profile))
        {
            config.Profile = Profiles.IsValid(seed.Profile) ? seed.Profile : Profiles.Okta;
        }
        return loaded;
    }

    private void Save(DirectoryState current)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(current, fileJson));
        File.Move(temp, path, overwrite: true);
    }
}

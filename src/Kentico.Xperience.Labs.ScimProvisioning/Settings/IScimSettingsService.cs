namespace Kentico.Xperience.Labs.ScimProvisioning.Settings;

/// <summary>
/// Reads and saves the SCIM settings (database row with configuration defaults, PLAN D12). Reads are cached briefly,
/// so changes apply without a restart.
/// </summary>
public interface IScimSettingsService
{
    /// <summary>
    /// The settings in effect.
    /// </summary>
    public ScimSettings GetSettings();

    /// <summary>
    /// Saves the settings to the database (creates the row on first save) and clears this instance's cache.
    /// </summary>
    public void SaveSettings(ScimSettings settings);
}

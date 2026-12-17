using System.Globalization;
using System.Text.Json;
using Avalonia;
using Avalonia.Styling;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Center.ViewModels;

public sealed partial class Preferences : ObservableObject
{
    private readonly string _path;
    private readonly Action<string> _error;
    private sealed record Values(int Language, int Theme);

    [ObservableProperty] public partial int LanguageIndex { get; set; }
    [ObservableProperty] public partial int ThemeIndex { get; set; }

    public Preferences(string path, Action<string> error)
    {
        _path = path;
        _error = error;
        var values = new Values(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "zh" ? 0 : 1, 0);
        try
        {
            if (File.Exists(path))
            {
                var saved = JsonSerializer.Deserialize<Values>(File.ReadAllText(path));
                values = saved is { Language: 0 or 1, Theme: >= 0 and <= 2 } ? saved : throw new JsonException(path);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException) { error(e.Message); }
        _loading = true;
        LanguageIndex = values.Language;
        ThemeIndex = values.Theme;
        _loading = false;
        Apply();
    }

    private bool _loading;
    partial void OnLanguageIndexChanged(int value) => Save();
    partial void OnThemeIndexChanged(int value) => Save();

    private void Apply()
    {
        Language.Instance.UpdateCulture(CultureInfo.GetCultureInfo(LanguageIndex == 0 ? "zh-Hans" : "en"));
        if (Application.Current is { } app)
            app.RequestedThemeVariant = ThemeIndex switch
            {
                1 => ThemeVariant.Light,
                2 => ThemeVariant.Dark,
                _ => ThemeVariant.Default
            };
    }

    private void Save()
    {
        if (_loading || LanguageIndex < 0 || ThemeIndex < 0) return;
        Apply();
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            File.WriteAllText(_path, JsonSerializer.Serialize(new Values(LanguageIndex, ThemeIndex)));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { _error(e.Message); }
    }
}

using Irihi.Lingua;

namespace Center;

[LinguaManager("./Resources/Strings.json")]
public partial class Language
{
    public static IObservable<string?> Lookup(string key) =>
        Instance.GetObservable(key) ?? throw new KeyNotFoundException(key);

    public static string Read(string key) => ((LinguaObservableString)Lookup(key)).CurrentValue ?? key;
}

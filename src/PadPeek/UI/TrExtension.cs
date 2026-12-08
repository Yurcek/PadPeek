using System;
using System.Windows;
using System.Windows.Data;
using System.Windows.Markup;
using PadPeek.Services;

namespace PadPeek.UI;

/// <summary><c>{l:Tr settings.language}</c>: a translated string that follows language changes.</summary>
[MarkupExtensionReturnType(typeof(object))]
public sealed class TrExtension : MarkupExtension
{
    public TrExtension() { }

    public TrExtension(string key) => Key = key;

    [ConstructorArgument("key")]
    public string Key { get; set; } = "";

    public override object ProvideValue(IServiceProvider serviceProvider) =>
        new Binding($"[{Key}]") { Source = Loc.I, Mode = BindingMode.OneWay }.ProvideValue(serviceProvider);
}

/// <summary>Keeps a window's xml:lang in step with the UI language (CJK font choice, StringFormat culture).</summary>
public static class LanguageFollower
{
    public static void Attach(Window w)
    {
        void Set() => w.Language = XmlLanguage.GetLanguage(Loc.I.Culture.IetfLanguageTag);
        Set();
        Loc.I.PropertyChanged += (_, _) => Set();
    }
}

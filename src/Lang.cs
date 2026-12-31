using System.Globalization;

// Use the Windows display language, independently of the region and keyboard.
internal static class Lang {
    internal static readonly bool Chinese=CultureInfo.CurrentUICulture.TwoLetterISOLanguageName=="zh";
    internal static string Text(string zh,string en){return Chinese?zh:en;}
}

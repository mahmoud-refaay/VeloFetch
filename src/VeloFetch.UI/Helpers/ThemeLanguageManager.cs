using System;
using System.Linq;
using System.Windows;

namespace VeloFetch.UI.Helpers
{
    public static class ThemeLanguageManager
    {
        public static void SetTheme(string theme)
        {
            var app = System.Windows.Application.Current;
            if (app == null) return;

            var existingThemes = app.Resources.MergedDictionaries
                .Where(d => d.Source != null && d.Source.OriginalString.Contains("Themes/"))
                .ToList();

            foreach (var existingTheme in existingThemes)
            {
                app.Resources.MergedDictionaries.Remove(existingTheme);
            }

            var themeName = theme.ToLowerInvariant() == "light" ? "LightTheme" : "DarkTheme";
            var newTheme = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Themes/{themeName}.xaml", UriKind.RelativeOrAbsolute)
            };

            app.Resources.MergedDictionaries.Add(newTheme);
        }

        public static void SetLanguage(string lang)
        {
            var app = System.Windows.Application.Current;
            if (app == null) return;

            // Find existing language dictionary
            var existingLang = app.Resources.MergedDictionaries
                .FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains("Languages/"));

            if (existingLang != null)
            {
                app.Resources.MergedDictionaries.Remove(existingLang);
            }

            // Load new language dictionary
            var langCode = lang.ToLowerInvariant() == "ar" ? "ar" : "en";
            var newLang = new ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/Languages/Language.{langCode}.xaml", UriKind.RelativeOrAbsolute)
            };

            app.Resources.MergedDictionaries.Add(newLang);
        }
    }
}

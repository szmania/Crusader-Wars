using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Threading;
using System.Windows.Forms;
using System.Xml;

namespace CrusaderWars.client
{
    public static class LocalizationService
    {
        private static ResourceManager _resourceManager;
        private static CultureInfo _currentCulture = CultureInfo.GetCultureInfo("en");
        private static readonly string _settingsFile = @".\settings\Language.xml";

        // Supported languages with their culture codes and display names
        public static readonly Dictionary<string, LanguageInfo> SupportedLanguages = new Dictionary<string, LanguageInfo>(StringComparer.OrdinalIgnoreCase)
        {
            { "en", new LanguageInfo { Code = "en", Name = "English", NativeName = "English", FlagResource = "flag_en" } },
            { "fr", new LanguageInfo { Code = "fr", Name = "French", NativeName = "Français", FlagResource = "flag_fr" } },
            { "de", new LanguageInfo { Code = "de", Name = "German", NativeName = "Deutsch", FlagResource = "flag_de" } },
            { "ja", new LanguageInfo { Code = "ja", Name = "Japanese", NativeName = "日本語", FlagResource = "flag_jp" } },
            { "ko", new LanguageInfo { Code = "ko", Name = "Korean", NativeName = "한국어", FlagResource = "flag_kr" } },
            { "pl", new LanguageInfo { Code = "pl", Name = "Polish", NativeName = "Polski", FlagResource = "flag_pl" } },
            { "ru", new LanguageInfo { Code = "ru", Name = "Russian", NativeName = "Русский", FlagResource = "flag_ru" } },
            { "zh-CN", new LanguageInfo { Code = "zh-CN", Name = "Simplified Chinese", NativeName = "简体中文", FlagResource = "flag_cn" } },
            { "es", new LanguageInfo { Code = "es", Name = "Spanish", NativeName = "Español", FlagResource = "flag_es" } },
            { "pt", new LanguageInfo { Code = "pt", Name = "Portuguese", NativeName = "Português", FlagResource = "flag_pt" } },
            { "tr", new LanguageInfo { Code = "tr", Name = "Turkish", NativeName = "Türkçe", FlagResource = "flag_tr" } },
        };

        public class LanguageInfo
        {
            public string Code { get; set; }
            public string Name { get; set; }
            public string NativeName { get; set; }
            public string FlagResource { get; set; }
        }

        /// <summary>
        /// Initialize the localization service
        /// </summary>
        public static void Initialize()
        {
            // Load the resource manager for the main UI strings
            _resourceManager = new ResourceManager("CrusaderWars.client.Strings", Assembly.GetExecutingAssembly());
            
            // Load saved language preference
            LoadLanguagePreference();
            
            // Apply the culture
            ApplyCulture(_currentCulture);
        }

        /// <summary>
        /// Get the current culture
        /// </summary>
        public static CultureInfo CurrentCulture => _currentCulture;

        /// <summary>
        /// Get a localized string by key
        /// </summary>
        public static string GetString(string key)
        {
            try
            {
                string value = _resourceManager?.GetString(key, _currentCulture);
                return value ?? key; // Return key if not found
            }
            catch
            {
                return key;
            }
        }

        /// <summary>
        /// Get a localized string with formatting
        /// </summary>
        public static string GetString(string key, params object[] args)
        {
            string format = GetString(key);
            try
            {
                return string.Format(_currentCulture, format, args);
            }
            catch
            {
                return format;
            }
        }

        /// <summary>
        /// Set the current language
        /// </summary>
        public static bool SetLanguage(string languageCode)
        {
            if (!SupportedLanguages.ContainsKey(languageCode))
                return false;

            CultureInfo culture;
            try
            {
                culture = CultureInfo.GetCultureInfo(languageCode);
            }
            catch
            {
                return false;
            }

            _currentCulture = culture;
            ApplyCulture(culture);
            SaveLanguagePreference(languageCode);

            return true;
        }

        /// <summary>
        /// Apply culture to the current thread
        /// </summary>
        private static void ApplyCulture(CultureInfo culture)
        {
            Thread.CurrentThread.CurrentUICulture = culture;
            Thread.CurrentThread.CurrentCulture = culture;
        }

        /// <summary>
        /// Load language preference from settings file
        /// </summary>
        private static void LoadLanguagePreference()
        {
            try
            {
                if (File.Exists(_settingsFile))
                {
                    XmlDocument doc = new XmlDocument();
                    doc.Load(_settingsFile);
                    XmlNode node = doc.SelectSingleNode("//Language");
                    if (node != null && !string.IsNullOrEmpty(node.InnerText))
                    {
                        string savedLanguage = node.InnerText.Trim();
                        if (SupportedLanguages.ContainsKey(savedLanguage))
                        {
                            _currentCulture = CultureInfo.GetCultureInfo(savedLanguage);
                            return;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error loading language preference: {ex.Message}");
            }

            // No saved preference: auto-detect from the OS on first launch.
            _currentCulture = DetectSystemLanguage();
        }

        /// <summary>
        /// Maps the current OS UI culture to a supported language, falling back to English.
        /// </summary>
        private static CultureInfo DetectSystemLanguage()
        {
            CultureInfo ui = CultureInfo.CurrentUICulture;

            // Exact match first (e.g. "zh-CN"), then neutral parent (e.g. "fr-FR" -> "fr").
            if (SupportedLanguages.ContainsKey(ui.Name))
                return CultureInfo.GetCultureInfo(ui.Name);
            if (SupportedLanguages.ContainsKey(ui.TwoLetterISOLanguageName))
                return CultureInfo.GetCultureInfo(ui.TwoLetterISOLanguageName);

            return CultureInfo.GetCultureInfo("en");
        }

        /// <summary>
        /// Persist the language preference to settings/Language.xml.
        /// </summary>
        private static void SaveLanguagePreference(string languageCode)
        {
            try
            {
                string dir = Path.GetDirectoryName(_settingsFile)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                XmlDocument doc = new XmlDocument();
                if (File.Exists(_settingsFile))
                    doc.Load(_settingsFile);
                else
                    doc.AppendChild(doc.CreateXmlDeclaration("1.0", "UTF-8", null));

                XmlElement? root = doc.DocumentElement;
                if (root == null || root.Name != "Localization")
                {
                    root = doc.CreateElement("Localization");
                    doc.AppendChild(root);
                }

                XmlNode? node = root.SelectSingleNode("Language");
                if (node == null)
                {
                    node = doc.CreateElement("Language");
                    root.AppendChild(node);
                }
                node.InnerText = languageCode;
                doc.Save(_settingsFile);
            }
            catch (Exception ex)
            {
                Program.Logger.Debug($"Error saving language preference: {ex.Message}");
            }
        }
    }

    /// <summary>
    /// Implemented by forms that support runtime language switching. The language
    /// selector on HomePage calls ApplyLocalization() directly on the open form after
    /// LocalizationService.SetLanguage succeeds, so visible text updates without a restart.
    /// </summary>
    public interface ILocalizableForm
    {
        void ApplyLocalization();
    }
}
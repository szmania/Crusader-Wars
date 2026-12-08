using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Resources;
using System.Threading;
using System.Windows.Forms;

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
                Program.Logger.Debug($
using System;
using System.Globalization;
using System.Windows;

namespace RQSapp.Resources.Languages
{
    public static class LocalizedResourceHelper
    {
        public static string GetString(string key, params object[] args)
        {
            if (string.IsNullOrEmpty(key))
                return string.Empty;

            var rawObj = Application.Current?.TryFindResource(key);

            if (rawObj is string template)
            {
                return args != null && args.Length > 0
                    ? string.Format(CultureInfo.CurrentCulture, template, args)
                    : template;
            }

            // Return missing key placeholder if non-existent in all merged dictionaries
            return $"[{key}]";
        }
    }
}
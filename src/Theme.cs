using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace PickPin
{
    /// <summary>Tetra 청록 액센트 기반 팔레트. Application.Resources에 브러시를 넣고
    /// DynamicResource로 참조하면 테마 전환 시 전체 UI가 따라간다.</summary>
    internal static class Theme
    {
        public static bool IsDark { get; private set; }

        public static Color Accent { get { return IsDark ? C("#2DD4BF") : C("#0F766E"); } }
        public static Color AccentDeep { get { return C("#0F766E"); } }

        private static Color C(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private static SolidColorBrush B(string hex)
        {
            var b = new SolidColorBrush(C(hex));
            b.Freeze();
            return b;
        }

        public static bool SystemIsDark()
        {
            try
            {
                using (var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                {
                    if (key != null)
                    {
                        object v = key.GetValue("AppsUseLightTheme");
                        if (v is int) return (int)v == 0;
                    }
                }
            }
            catch { }
            return false;
        }

        public static void Apply(ThemeMode mode)
        {
            IsDark = mode == ThemeMode.Dark || (mode == ThemeMode.Auto && SystemIsDark());
            var r = Application.Current.Resources;
            if (IsDark)
            {
                r["Bg"] = B("#10151C");
                r["Surface"] = B("#171E28");
                r["Surface2"] = B("#1E2733");
                r["Text"] = B("#E6EDF3");
                r["SubText"] = B("#8B98A5");
                r["Border"] = B("#26313F");
                r["Accent"] = B("#2DD4BF");
                r["AccentHover"] = B("#5EEAD4");
                r["OnAccent"] = B("#04211D");
                r["BadgeBg"] = B("#0B2E2A");
                r["Danger"] = B("#F87171");
            }
            else
            {
                r["Bg"] = B("#F4F7F7");
                r["Surface"] = B("#FFFFFF");
                r["Surface2"] = B("#EAF2F1");
                r["Text"] = B("#14201E");
                r["SubText"] = B("#5C6B68");
                r["Border"] = B("#DCE7E5");
                r["Accent"] = B("#0F766E");
                r["AccentHover"] = B("#115E59");
                r["OnAccent"] = B("#FFFFFF");
                r["BadgeBg"] = B("#CCFBF1");
                r["Danger"] = B("#DC2626");
            }
            // アクセントのグラデーション(大きいボタン用)
            var grad = new LinearGradientBrush(
                C("#14B8A6"), C("#0F766E"), new Point(0, 0), new Point(1, 1));
            grad.Freeze();
            r["AccentGradient"] = grad;
        }
    }
}

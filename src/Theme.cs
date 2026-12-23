using System;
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

        /// <summary>Windows 自体のテーマ(AppsUseLightTheme)。アプリのテーマ設定とは別に、
        /// 他の窓の上に描く枠の色はこちらで決める(背景になる窓の明暗に合わせるため)。</summary>
        public static bool WindowsIsDark { get; private set; }

        /// <summary>Windows テーマが実行中に変わったとき。</summary>
        public static event Action WindowsThemeChanged;

        public static Color Accent { get { return IsDark ? C("#2DD4BF") : C("#0F766E"); } }
        public static Color AccentDeep { get { return C("#0F766E"); } }

        // 枠・ラベルの色は Windows テーマ基準。ライトでは濃い青緑/橙、
        // ダークでは明るい青緑/橙にして、どちらの背景でも見えるようにする。
        public static Color BorderAccent
        {
            get { return WindowsIsDark ? C("#2DD4BF") : C("#0F766E"); }
        }
        public static Color BorderPinnedAccent
        {
            get { return WindowsIsDark ? C("#FB923C") : C("#EA580C"); }
        }
        public static Color BorderLabelBg
        {
            get { return WindowsIsDark ? C("#115E59") : C("#0F766E"); }
        }
        public static Color BorderPinnedLabelBg
        {
            get { return WindowsIsDark ? C("#9A3412") : C("#C2410C"); }
        }

        /// <summary>Windows テーマを読み直し、変わっていたら通知する。</summary>
        public static bool RefreshWindowsTheme()
        {
            bool dark = SystemIsDark();
            if (dark == WindowsIsDark) return false;
            WindowsIsDark = dark;
            var handler = WindowsThemeChanged;
            if (handler != null) handler();
            return true;
        }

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
            WindowsIsDark = SystemIsDark();
            IsDark = mode == ThemeMode.Dark || (mode == ThemeMode.Auto && WindowsIsDark);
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

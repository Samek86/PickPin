using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;

namespace PickPin
{
    internal static class Ui
    {
        public static readonly FontFamily Font =
            new FontFamily("Yu Gothic UI, Meiryo UI, Meiryo, Segoe UI");

        public static TextBlock Text(string text, double size, string brushKey,
            FontWeight? weight = null)
        {
            var tb = new TextBlock
            {
                Text = text,
                FontSize = size,
                FontFamily = Font,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            if (weight.HasValue) tb.FontWeight = weight.Value;
            tb.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
            return tb;
        }

        /// <summary>角丸の通常ボタン。背景/文字色はリソースキーで指定。</summary>
        public static Button Button(string text, string bgKey, string fgKey,
            double fontSize = 12, Thickness? padding = null)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = Font,
                FontSize = fontSize,
                Cursor = Cursors.Hand,
                Padding = padding ?? new Thickness(12, 6, 12, 6),
                BorderThickness = new Thickness(0)
            };
            btn.SetResourceReference(Control.BackgroundProperty, bgKey);
            btn.SetResourceReference(Control.ForegroundProperty, fgKey);
            btn.Template = RoundedButtonTemplate(8);
            return btn;
        }

        public static Button TextButton(string text, string fgKey, double fontSize = 12)
        {
            var btn = new Button
            {
                Content = text,
                FontFamily = Font,
                FontSize = fontSize,
                Cursor = Cursors.Hand,
                Padding = new Thickness(4, 2, 4, 2),
                BorderThickness = new Thickness(0),
                Background = Brushes.Transparent
            };
            btn.SetResourceReference(Control.ForegroundProperty, fgKey);
            btn.Template = RoundedButtonTemplate(6);
            return btn;
        }

        public static ControlTemplate RoundedButtonTemplate(double radius)
        {
            var template = new ControlTemplate(typeof(Button));
            var border = new FrameworkElementFactory(typeof(Border));
            border.SetBinding(Border.BackgroundProperty,
                new System.Windows.Data.Binding("Background")
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(
                        System.Windows.Data.RelativeSourceMode.TemplatedParent)
                });
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetBinding(Border.PaddingProperty,
                new System.Windows.Data.Binding("Padding")
                {
                    RelativeSource = new System.Windows.Data.RelativeSource(
                        System.Windows.Data.RelativeSourceMode.TemplatedParent)
                });
            var presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty,
                HorizontalAlignment.Center);
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty,
                VerticalAlignment.Center);
            border.AppendChild(presenter);
            template.VisualTree = border;

            var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
            hover.Setters.Add(new Setter(UIElement.OpacityProperty, 0.86));
            template.Triggers.Add(hover);
            var pressed = new Trigger
            {
                Property = System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty,
                Value = true
            };
            pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.72));
            template.Triggers.Add(pressed);
            var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
            disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.4));
            template.Triggers.Add(disabled);
            return template;
        }

        public static Border Card()
        {
            var border = new Border
            {
                CornerRadius = new CornerRadius(12),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 8)
            };
            border.SetResourceReference(Border.BackgroundProperty, "Surface");
            border.SetResourceReference(Border.BorderBrushProperty, "Border");
            return border;
        }

        /// <summary>細い角丸スクロールバー(テーマ追従)。</summary>
        public static void ApplyThinScrollBar(ScrollViewer sv)
        {
            const string xaml =
                "<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' " +
                "xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' " +
                "TargetType='ScrollBar'>" +
                "<Setter Property='Width' Value='9'/>" +
                "<Setter Property='Background' Value='Transparent'/>" +
                "<Setter Property='Template'><Setter.Value>" +
                "<ControlTemplate TargetType='ScrollBar'>" +
                "<Grid Background='Transparent'>" +
                "<Track x:Name='PART_Track' IsDirectionReversed='True'>" +
                "<Track.DecreaseRepeatButton>" +
                "<RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>" +
                "</Track.DecreaseRepeatButton>" +
                "<Track.Thumb><Thumb>" +
                "<Thumb.Template><ControlTemplate TargetType='Thumb'>" +
                "<Border CornerRadius='4' Margin='2,0' Opacity='0.55' " +
                "Background='{DynamicResource SubText}'/>" +
                "</ControlTemplate></Thumb.Template>" +
                "</Thumb></Track.Thumb>" +
                "<Track.IncreaseRepeatButton>" +
                "<RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>" +
                "</Track.IncreaseRepeatButton>" +
                "</Track></Grid>" +
                "</ControlTemplate></Setter.Value></Setter></Style>";
            try
            {
                var style = (Style)XamlReader.Parse(xaml);
                sv.Resources[typeof(ScrollBar)] = style;
            }
            catch { }
        }

        public static Border Badge(string text)
        {
            var tb = Text(text, 10.5, "Accent", FontWeights.SemiBold);
            var border = new Border
            {
                CornerRadius = new CornerRadius(99),
                Padding = new Thickness(8, 2, 8, 3),
                Child = tb,
                HorizontalAlignment = HorizontalAlignment.Left
            };
            border.SetResourceReference(Border.BackgroundProperty, "BadgeBg");
            return border;
        }
    }
}

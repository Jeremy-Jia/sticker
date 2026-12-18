using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Shell;

namespace DeskNotes
{
    internal static class UI
    {
        internal static readonly FontFamily Font = new FontFamily("Segoe UI, Microsoft YaHei UI");
        internal static readonly Brush Shell = Brush("#181B1C");
        internal static readonly Brush Card = Brush("#222627");
        internal static readonly Brush Line = Brush("#353A3A");
        internal static readonly Brush Ink = Brush("#F2F5EF");
        internal static readonly Brush Muted = Brush("#A9B3AC");
        internal static readonly Brush Lime = Brush("#C8EB98");
        internal static readonly Brush DarkInk = Brush("#162016");

        private static readonly ControlTemplate ButtonTemplate = (ControlTemplate)XamlReader.Parse(@"
<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Button'>
  <Border x:Name='Plate' Background='{TemplateBinding Background}' CornerRadius='7' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' SnapsToDevicePixels='True'>
    <Grid>
      <Border x:Name='Shade' CornerRadius='6' Background='Transparent'/>
      <ContentPresenter Margin='{TemplateBinding Padding}' VerticalAlignment='Center' HorizontalAlignment='{TemplateBinding HorizontalContentAlignment}' RecognizesAccessKey='True'/>
    </Grid>
  </Border>
  <ControlTemplate.Triggers>
    <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Shade' Property='Background' Value='#19FFFFFF'/></Trigger>
    <Trigger Property='IsPressed' Value='True'><Setter TargetName='Shade' Property='Background' Value='#21000000'/></Trigger>
    <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Plate' Property='BorderBrush' Value='#738F78'/><Setter TargetName='Plate' Property='BorderThickness' Value='1'/></Trigger>
    <Trigger Property='IsEnabled' Value='False'><Setter TargetName='Plate' Property='Opacity' Value='0.46'/></Trigger>
  </ControlTemplate.Triggers>
</ControlTemplate>");

        private static readonly Style ScrollBarStyle = (Style)XamlReader.Parse(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='ScrollBar'>
  <Setter Property='Width' Value='10'/>
  <Setter Property='MinWidth' Value='10'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Border Background='Transparent' Padding='2,3,2,3'>
          <Track x:Name='PART_Track' IsDirectionReversed='True' Focusable='False'>
            <Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Focusable='False' Opacity='0'/></Track.DecreaseRepeatButton>
            <Track.Thumb><Thumb MinHeight='16' Focusable='False'><Thumb.Template><ControlTemplate TargetType='Thumb'>
              <Border x:Name='Handle' CornerRadius='3' Background='#77899185'/>
              <ControlTemplate.Triggers>
                <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Handle' Property='Background' Value='#B8899185'/></Trigger>
                <Trigger Property='IsDragging' Value='True'><Setter TargetName='Handle' Property='Background' Value='#E4899185'/></Trigger>
              </ControlTemplate.Triggers>
            </ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
            <Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Focusable='False' Opacity='0'/></Track.IncreaseRepeatButton>
          </Track>
        </Border>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

        internal static SolidColorBrush Brush(string hex)
        {
            return Brush((Color)ColorConverter.ConvertFromString(hex));
        }

        internal static SolidColorBrush Brush(Color color)
        {
            var result = new SolidColorBrush(color);
            result.Freeze();
            return result;
        }

        internal static Color Mix(Color basis, Color tint, double ratio)
        {
            return Color.FromRgb(
                (byte)(basis.R + (tint.R - basis.R) * ratio),
                (byte)(basis.G + (tint.G - basis.G) * ratio),
                (byte)(basis.B + (tint.B - basis.B) * ratio));
        }

        internal static TextBlock Text(string caption, double size, Brush color, bool strong = false)
        {
            return new TextBlock { Text = caption, FontSize = size, Foreground = color,
                FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal,
                VerticalAlignment = VerticalAlignment.Center };
        }

        internal static Button Button(object content, string label, Action action, double width = double.NaN, double height = 31)
        {
            var button = new Button { Content = content, FontFamily = Font, FontSize = 13,
                Width = width, Height = height, Foreground = Ink, Background = Brushes.Transparent,
                BorderThickness = new Thickness(0), Padding = new Thickness(7, 0, 7, 0),
                HorizontalContentAlignment = HorizontalAlignment.Center, Template = ButtonTemplate,
                Cursor = Cursors.Hand };
            if (!string.IsNullOrEmpty(label)) Name(button, label);
            if (action != null) button.Click += delegate { action(); };
            return button;
        }

        internal static void Name(FrameworkElement element, string label)
        {
            element.ToolTip = label;
            AutomationProperties.SetName(element, label);
        }

        internal static FrameworkElement Icon(string name, Brush color, double size = 16)
        {
            string path;
            switch (name)
            {
                case "add": path = "M8 3 L8 13 M3 8 L13 8"; break;
                case "close": path = "M4 4 L12 12 M4 12 L12 4"; break;
                case "pin": path = "M7 2 L12 4 L11 5.5 L11 8 L12.4 10.5 L5.7 9 L5 6.7 L7 5 L7 2 M7.6 9.5 L5.8 14"; break;
                case "list": path = "M4 2.8 H13 V12 H4 Z M2 5 V14 H10 M6.5 6 H10.7 M6.5 8.8 H10.7"; break;
                case "file": path = "M4 2 H9 L12.5 5.5 V14 H4 Z M9 2 V5.5 H12.5 M6 8.5 H10.5 M6 11 H10.5"; break;
                case "dots": path = "M3 8 L3.1 8 M8 8 L8.1 8 M13 8 L13.1 8"; break;
                case "check": path = "M3.5 8 L6.5 11 L12.5 5"; break;
                case "grip": path = "M13 5 L13.1 5 M13 9 L13.1 9 M9 9 L9.1 9 M5 13 L5.1 13 M9 13 L9.1 13 M13 13 L13.1 13"; break;
                default: throw new ArgumentOutOfRangeException("name");
            }
            var drawing = new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Stroke = color,
                StrokeThickness = name == "dots" || name == "grip" ? 2 : 1.35,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round };
            var canvas = new Canvas { Width = 16, Height = 16, IsHitTestVisible = false };
            canvas.Children.Add(drawing);
            return new Viewbox { Child = canvas, Width = size, Height = size, IsHitTestVisible = false };
        }

        internal static void Put(Grid grid, UIElement child, int row, int column = 0)
        {
            Grid.SetRow(child, row);
            Grid.SetColumn(child, column);
            grid.Children.Add(child);
        }

        internal static void AutoColumns(Grid grid, int count)
        {
            for (int i = 0; i < count; i++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        internal static void Rows(Grid grid, params double[] heights)
        {
            foreach (var height in heights) grid.RowDefinitions.Add(new RowDefinition {
                Height = height < 0 ? new GridLength(1, GridUnitType.Star) : new GridLength(height) });
        }

        internal static void Chrome(Window window, double resizeGrip)
        {
            window.WindowStyle = WindowStyle.None;
            window.ResizeMode = ResizeMode.CanResize;
            window.Background = Shell;
            window.FontFamily = Font;
            window.UseLayoutRounding = true;
            window.SnapsToDevicePixels = true;
            window.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)] = ScrollBarStyle;
            WindowChrome.SetWindowChrome(window, new WindowChrome { CaptionHeight = 0, GlassFrameThickness = new Thickness(0),
                ResizeBorderThickness = new Thickness(resizeGrip), CornerRadius = new CornerRadius(9), UseAeroCaptionButtons = false });
        }

        internal static void Drag(Window window, FrameworkElement surface)
        {
            surface.MouseLeftButtonDown += delegate(object sender, MouseButtonEventArgs args) {
                if (args.ButtonState == MouseButtonState.Pressed) {
                    args.Handled = true;
                    window.DragMove();
                }
            };
        }

        internal sealed class DialogOwner : System.Windows.Forms.IWin32Window
        {
            internal DialogOwner(Window owner) { Handle = new WindowInteropHelper(owner).Handle; }
            public IntPtr Handle { get; private set; }
        }
    }
}

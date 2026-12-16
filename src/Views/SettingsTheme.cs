using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

namespace TuckDock.Views;

/// <summary>
/// 设置窗口统一视觉与零依赖手写控件模板（Win11 浅色卡片风，保持 net48 零外部依赖）。
/// </summary>
internal static class SettingsTheme
{
    internal static readonly SolidColorBrush PageBg = Brush(244, 247, 251);
    internal static readonly SolidColorBrush SidebarBg = Brush(237, 242, 250);
    internal static readonly SolidColorBrush CardBg = Brushes.White;
    internal static readonly SolidColorBrush CardBorder = Brush(224, 232, 244);
    internal static readonly SolidColorBrush Divider = Brush(238, 242, 249);
    internal static readonly SolidColorBrush Ink = Brush(30, 48, 75);
    internal static readonly SolidColorBrush Muted = Brush(100, 116, 139);
    internal static readonly SolidColorBrush Accent = Brush(30, 103, 210);
    internal static readonly SolidColorBrush AccentPale = Brush(230, 240, 253);
    internal static readonly SolidColorBrush AccentHover = Brush(214, 230, 252);
    internal static readonly SolidColorBrush SubtleBg = Brush(241, 245, 249);
    internal static readonly SolidColorBrush SubtleHover = Brush(226, 234, 245);
    internal static readonly SolidColorBrush NavActiveBg = Brush(222, 235, 253);

    private static SolidColorBrush Brush(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    internal static readonly Style ToggleSwitchStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='CheckBox'>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='VerticalAlignment' Value='Center'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='CheckBox'>
        <StackPanel Orientation='Horizontal' VerticalAlignment='Center' Background='Transparent'>
          <Border x:Name='track' Width='40' Height='22' CornerRadius='11'
                  Background='#E2E8F0' BorderBrush='#CBD5E1' BorderThickness='1' VerticalAlignment='Center'>
            <Ellipse x:Name='knob' Width='16' Height='16' Fill='#FFFFFF'
                     HorizontalAlignment='Left' VerticalAlignment='Center' Margin='2,0,2,0'/>
          </Border>
          <ContentPresenter x:Name='cp' Margin='10,0,0,0' VerticalAlignment='Center' RecognizesAccessKey='True'/>
        </StackPanel>
        <ControlTemplate.Triggers>
          <Trigger Property='Content' Value='{x:Null}'>
            <Setter TargetName='cp' Property='Visibility' Value='Collapsed'/>
          </Trigger>
          <Trigger Property='IsChecked' Value='True'>
            <Setter TargetName='track' Property='Background' Value='#1E67D2'/>
            <Setter TargetName='track' Property='BorderBrush' Value='#1E67D2'/>
            <Setter TargetName='knob' Property='HorizontalAlignment' Value='Right'/>
          </Trigger>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='track' Property='Opacity' Value='0.9'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter TargetName='track' Property='Opacity' Value='0.45'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    internal static readonly Style PillButtonStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Button'>
  <Setter Property='Foreground' Value='#1E67D2'/>
  <Setter Property='Background' Value='#E6F0FD'/>
  <Setter Property='BorderBrush' Value='#D2E3FA'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='Padding' Value='14,6,14,6'/>
  <Setter Property='FontSize' Value='13'/>
  <Setter Property='Cursor' Value='Hand'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Button'>
        <Border x:Name='bd' CornerRadius='8' Background='{TemplateBinding Background}'
                BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'
                Padding='{TemplateBinding Padding}'>
          <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsMouseOver' Value='True'>
            <Setter TargetName='bd' Property='Opacity' Value='0.88'/>
          </Trigger>
          <Trigger Property='IsEnabled' Value='False'>
            <Setter TargetName='bd' Property='Opacity' Value='0.45'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    internal static readonly Style InputStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='TextBox'>
  <Setter Property='Padding' Value='8,5,8,5'/>
  <Setter Property='FontSize' Value='13'/>
  <Setter Property='Foreground' Value='#1E304B'/>
  <Setter Property='Background' Value='#F8FAFD'/>
  <Setter Property='BorderBrush' Value='#CFDCEB'/>
  <Setter Property='BorderThickness' Value='1'/>
  <Setter Property='VerticalContentAlignment' Value='Center'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='TextBox'>
        <Border x:Name='bd' CornerRadius='6' Background='{TemplateBinding Background}'
                BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}'>
          <ScrollViewer x:Name='PART_ContentHost' Margin='2,0,2,0'/>
        </Border>
        <ControlTemplate.Triggers>
          <Trigger Property='IsKeyboardFocused' Value='True'>
            <Setter TargetName='bd' Property='BorderBrush' Value='#1E67D2'/>
            <Setter TargetName='bd' Property='Background' Value='#FFFFFF'/>
          </Trigger>
        </ControlTemplate.Triggers>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    internal static readonly Style SlimScrollBarStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='ScrollBar'>
  <Setter Property='Width' Value='8'/>
  <Setter Property='MinWidth' Value='8'/>
  <Setter Property='Margin' Value='2,4,2,4'/>
  <Setter Property='Background' Value='Transparent'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='ScrollBar'>
        <Track x:Name='PART_Track' IsDirectionReversed='True'>
          <Track.DecreaseRepeatButton>
            <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False'/>
          </Track.DecreaseRepeatButton>
          <Track.IncreaseRepeatButton>
            <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False'/>
          </Track.IncreaseRepeatButton>
          <Track.Thumb>
            <Thumb>
              <Thumb.Template>
                <ControlTemplate TargetType='Thumb'>
                  <Border x:Name='pill' Width='6' CornerRadius='3' Background='#C6D8F0' HorizontalAlignment='Center'/>
                  <ControlTemplate.Triggers>
                    <Trigger Property='IsMouseOver' Value='True'>
                      <Setter TargetName='pill' Property='Background' Value='#8EB3E8'/>
                    </Trigger>
                    <Trigger Property='IsDragging' Value='True'>
                      <Setter TargetName='pill' Property='Background' Value='#1E67D2'/>
                    </Trigger>
                  </ControlTemplate.Triggers>
                </ControlTemplate>
              </Thumb.Template>
            </Thumb>
          </Track.Thumb>
        </Track>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    internal static readonly Style SliderStyle = ParseStyle(@"
<Style xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
       xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'
       TargetType='Slider'>
  <Setter Property='VerticalAlignment' Value='Center'/>
  <Setter Property='FocusVisualStyle' Value='{x:Null}'/>
  <Setter Property='Template'>
    <Setter.Value>
      <ControlTemplate TargetType='Slider'>
        <Grid VerticalAlignment='Center' Height='22'>
          <Border Height='4' CornerRadius='2' Background='#DCE6F4' VerticalAlignment='Center'/>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton>
              <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
                <RepeatButton.Template>
                  <ControlTemplate TargetType='RepeatButton'>
                    <Border Height='4' CornerRadius='2' Background='#1E67D2' VerticalAlignment='Center'/>
                  </ControlTemplate>
                </RepeatButton.Template>
              </RepeatButton>
            </Track.DecreaseRepeatButton>
            <Track.IncreaseRepeatButton>
              <RepeatButton Command='Slider.IncreaseLarge' Opacity='0' Focusable='False'/>
            </Track.IncreaseRepeatButton>
            <Track.Thumb>
              <Thumb Cursor='Hand'>
                <Thumb.Template>
                  <ControlTemplate TargetType='Thumb'>
                    <Ellipse Width='16' Height='16' Fill='#FFFFFF' Stroke='#1E67D2' StrokeThickness='2.5'/>
                  </ControlTemplate>
                </Thumb.Template>
              </Thumb>
            </Track.Thumb>
          </Track>
        </Grid>
      </ControlTemplate>
    </Setter.Value>
  </Setter>
</Style>");

    private static Style ParseStyle(string xaml) => (Style)XamlReader.Parse(xaml);

    internal static TextBlock SectionTitle(string text, bool first = false) => new()
    {
        Text = text,
        FontSize = 13.5,
        FontWeight = FontWeights.SemiBold,
        Foreground = Ink,
        Margin = new Thickness(2, first ? 2 : 16, 0, 6),
    };

    internal static Border Card(params UIElement[] rows)
    {
        var stack = new StackPanel();
        for (int i = 0; i < rows.Length; i++)
        {
            if (i > 0)
                stack.Children.Add(new Border { Height = 1, Background = Divider, Margin = new Thickness(14, 0, 14, 0) });
            stack.Children.Add(rows[i]);
        }
        return new Border
        {
            Background = CardBg,
            BorderBrush = CardBorder,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Margin = new Thickness(0, 0, 0, 8),
            Child = stack,
        };
    }

    internal static Grid CardRow(string title, string? subtitle, UIElement rightControl, double padY = 10)
    {
        var row = new Grid { Margin = new Thickness(14, padY, 14, padY) };
        row.ColumnDefinitions.Add(new ColumnDefinition());
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var textPanel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) };
        textPanel.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 13.5,
            Foreground = Ink,
            TextWrapping = TextWrapping.Wrap,
        });
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            textPanel.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                Foreground = Muted,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 2, 0, 0),
            });
        }
        row.Children.Add(textPanel);
        Grid.SetColumn(rightControl, 1);
        if (rightControl is FrameworkElement fe) fe.VerticalAlignment = VerticalAlignment.Center;
        row.Children.Add(rightControl);
        return row;
    }

    internal static Button StyledButton(string label, Action click, bool primary = false, bool subtle = false)
    {
        var btn = new Button { Content = label, Style = PillButtonStyle };
        if (primary)
        {
            btn.Background = Accent;
            btn.Foreground = Brushes.White;
            btn.BorderBrush = Accent;
        }
        else if (subtle)
        {
            btn.Background = SubtleBg;
            btn.Foreground = Ink;
            btn.BorderBrush = CardBorder;
        }
        btn.Click += (_, _) => click();
        return btn;
    }

    internal static CheckBox ToggleSwitch(bool isChecked, Action<bool> onChanged, string? name = null, string? accessibleName = null)
    {
        var cb = new CheckBox { IsChecked = isChecked, Style = ToggleSwitchStyle };
        if (!string.IsNullOrEmpty(name)) cb.Name = name;
        if (!string.IsNullOrEmpty(accessibleName))
            System.Windows.Automation.AutomationProperties.SetName(cb, accessibleName);
        cb.Click += (_, _) => onChanged(cb.IsChecked == true);
        return cb;
    }
}

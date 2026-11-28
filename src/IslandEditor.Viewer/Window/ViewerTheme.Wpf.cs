using System.Windows;
using System.Windows.Markup;

namespace IslandEditor.Viewer;

/// <summary>
/// The WPF side of the viewer chrome palette (viewer UI rules, not game data). The stock Aero2 templates
/// ignore Background on ComboBox, ScrollBar, Button chrome and GridView headers, so setting brushes left
/// those light; this dictionary replaces their templates with ones drawn from <see cref="ViewerTheme"/>.
/// It is merged into every viewer window (and the Application when one exists), so popups, context
/// menus and tooltips resolve the same implicit styles.
/// </summary>
internal static partial class ViewerTheme
{
	private static string Hex(int rgb) => $"#{rgb:X6}";

	private static readonly Lazy<string> Xaml = new(() => $$$"""
		<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation"
		                    xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
		  <SolidColorBrush x:Key="VtSurface" Color="{{{Hex(Surface)}}}"/>
		  <SolidColorBrush x:Key="VtRaised" Color="{{{Hex(Raised)}}}"/>
		  <SolidColorBrush x:Key="VtHover" Color="#383838"/>
		  <SolidColorBrush x:Key="VtBorder" Color="#3C3C3C"/>
		  <SolidColorBrush x:Key="VtText" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="VtDim" Color="{{{Hex(Dim)}}}"/>
		  <SolidColorBrush x:Key="VtAccent" Color="{{{Hex(Accent)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.WindowBrushKey}" Color="{{{Hex(Raised)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.WindowTextBrushKey}" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.ControlBrushKey}" Color="{{{Hex(Raised)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.ControlTextBrushKey}" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.MenuBrushKey}" Color="{{{Hex(Raised)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.MenuTextBrushKey}" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.InfoBrushKey}" Color="{{{Hex(Raised)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.InfoTextBrushKey}" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.HighlightBrushKey}" Color="#3A5670"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.HighlightTextBrushKey}" Color="{{{Hex(Text)}}}"/>
		  <SolidColorBrush x:Key="{x:Static SystemColors.GrayTextBrushKey}" Color="{{{Hex(Dim)}}}"/>

		  <Style TargetType="Button">
		    <Setter Property="Background" Value="{StaticResource VtRaised}"/>
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="BorderBrush" Value="{StaticResource VtBorder}"/>
		    <Setter Property="Padding" Value="10,4"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="Button">
		          <Border x:Name="b" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="3" Padding="{TemplateBinding Padding}">
		            <ContentPresenter HorizontalAlignment="Center" VerticalAlignment="Center" RecognizesAccessKey="True"/>
		          </Border>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.85"/></Trigger>
		            <Trigger Property="IsPressed" Value="True"><Setter TargetName="b" Property="Opacity" Value="0.7"/></Trigger>
		            <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VtAccent}"/><Setter TargetName="b" Property="BorderThickness" Value="1"/></Trigger>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="{StaticResource VtDim}"/><Setter TargetName="b" Property="Opacity" Value="0.5"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ToggleButton" x:Key="VtComboToggle">
		    <Setter Property="Focusable" Value="False"/>
		    <Setter Property="ClickMode" Value="Press"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ToggleButton">
		          <Border x:Name="b" Background="{StaticResource VtRaised}" BorderBrush="{StaticResource VtBorder}" BorderThickness="1" CornerRadius="3">
		            <Path HorizontalAlignment="Right" VerticalAlignment="Center" Margin="0,0,8,0" Data="M0,0 L4,4 L8,0" Stroke="{StaticResource VtDim}" StrokeThickness="1.5"/>
		          </Border>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{StaticResource VtHover}"/></Trigger>
		            <Trigger Property="IsChecked" Value="True"><Setter TargetName="b" Property="BorderBrush" Value="{StaticResource VtAccent}"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ComboBox">
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="MinHeight" Value="24"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ComboBox">
		          <Grid>
		            <ToggleButton Style="{StaticResource VtComboToggle}" IsChecked="{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}"/>
		            <ContentPresenter IsHitTestVisible="False" Margin="8,2,24,2" VerticalAlignment="Center" HorizontalAlignment="Left"
		                              Content="{TemplateBinding SelectionBoxItem}" ContentTemplate="{TemplateBinding SelectionBoxItemTemplate}"/>
		            <Popup x:Name="PART_Popup" Placement="Bottom" AllowsTransparency="True" Focusable="False" PopupAnimation="Fade"
		                   IsOpen="{TemplateBinding IsDropDownOpen}">
		              <Border Background="{StaticResource VtRaised}" BorderBrush="{StaticResource VtBorder}" BorderThickness="1"
		                      MinWidth="{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}" MaxHeight="{TemplateBinding MaxDropDownHeight}">
		                <ScrollViewer SnapsToDevicePixels="True"><ItemsPresenter KeyboardNavigation.DirectionalNavigation="Contained"/></ScrollViewer>
		              </Border>
		            </Popup>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="{StaticResource VtDim}"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ComboBoxItem">
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ComboBoxItem">
		          <Border x:Name="b" Background="Transparent" Padding="8,4"><ContentPresenter/></Border>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="{StaticResource VtHover}"/></Trigger>
		            <Trigger Property="IsSelected" Value="True"><Setter Property="Foreground" Value="{StaticResource VtAccent}"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ScrollBar">
		    <Setter Property="Background" Value="{StaticResource VtSurface}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ScrollBar">
		          <Grid Background="{TemplateBinding Background}" Width="10">
		            <Track x:Name="PART_Track" IsDirectionReversed="True">
		              <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageUpCommand" Opacity="0" Focusable="False"/></Track.DecreaseRepeatButton>
		              <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#4A4A4A" CornerRadius="4" Margin="2,0"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
		              <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageDownCommand" Opacity="0" Focusable="False"/></Track.IncreaseRepeatButton>
		            </Track>
		          </Grid>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		    <Style.Triggers>
		      <Trigger Property="Orientation" Value="Horizontal">
		        <Setter Property="Template">
		          <Setter.Value>
		            <ControlTemplate TargetType="ScrollBar">
		              <Grid Background="{TemplateBinding Background}" Height="10">
		                <Track x:Name="PART_Track">
		                  <Track.DecreaseRepeatButton><RepeatButton Command="ScrollBar.PageLeftCommand" Opacity="0" Focusable="False"/></Track.DecreaseRepeatButton>
		                  <Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="#4A4A4A" CornerRadius="4" Margin="0,2"/></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
		                  <Track.IncreaseRepeatButton><RepeatButton Command="ScrollBar.PageRightCommand" Opacity="0" Focusable="False"/></Track.IncreaseRepeatButton>
		                </Track>
		              </Grid>
		            </ControlTemplate>
		          </Setter.Value>
		        </Setter>
		      </Trigger>
		    </Style.Triggers>
		  </Style>

		  <Style TargetType="GridViewColumnHeader">
		    <Setter Property="Foreground" Value="{StaticResource VtDim}"/>
		    <Setter Property="HorizontalContentAlignment" Value="Left"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="GridViewColumnHeader">
		          <Grid>
		            <Border x:Name="b" Background="{StaticResource VtSurface}" BorderBrush="{StaticResource VtBorder}" BorderThickness="0,0,1,1" Padding="8,4">
		              <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="Center"/>
		            </Border>
		            <Thumb x:Name="PART_HeaderGripper" HorizontalAlignment="Right" Width="6" Margin="0,0,-3,0" Cursor="SizeWE">
		              <Thumb.Template><ControlTemplate TargetType="Thumb"><Border Background="Transparent"/></ControlTemplate></Thumb.Template>
		            </Thumb>
		          </Grid>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="b" Property="Background" Value="{StaticResource VtRaised}"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ContextMenu">
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ContextMenu">
		          <Border Background="{StaticResource VtRaised}" BorderBrush="{StaticResource VtBorder}" BorderThickness="1" Padding="2">
		            <StackPanel IsItemsHost="True" KeyboardNavigation.DirectionalNavigation="Cycle"/>
		          </Border>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="MenuItem">
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="MenuItem">
		          <Border x:Name="b" Background="Transparent" Padding="10,4">
		            <ContentPresenter ContentSource="Header" RecognizesAccessKey="True"/>
		          </Border>
		          <ControlTemplate.Triggers>
		            <Trigger Property="IsHighlighted" Value="True"><Setter TargetName="b" Property="Background" Value="{StaticResource VtHover}"/></Trigger>
		            <Trigger Property="IsEnabled" Value="False"><Setter Property="Foreground" Value="{StaticResource VtDim}"/></Trigger>
		          </ControlTemplate.Triggers>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="ToolTip">
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="Template">
		      <Setter.Value>
		        <ControlTemplate TargetType="ToolTip">
		          <Border Background="{StaticResource VtRaised}" BorderBrush="{StaticResource VtBorder}" BorderThickness="1" Padding="8,4" MaxWidth="520">
		            <ContentPresenter><ContentPresenter.Resources><Style TargetType="TextBlock"><Setter Property="TextWrapping" Value="Wrap"/></Style></ContentPresenter.Resources></ContentPresenter>
		          </Border>
		        </ControlTemplate>
		      </Setter.Value>
		    </Setter>
		  </Style>

		  <Style TargetType="TextBox">
		    <Setter Property="Background" Value="{StaticResource VtRaised}"/>
		    <Setter Property="Foreground" Value="{StaticResource VtText}"/>
		    <Setter Property="BorderBrush" Value="{StaticResource VtBorder}"/>
		    <Setter Property="CaretBrush" Value="{StaticResource VtText}"/>
		    <Setter Property="SelectionBrush" Value="{StaticResource VtAccent}"/>
		  </Style>
		</ResourceDictionary>
		""");

	/// <summary>A fresh copy per dispatcher thread: WPF resources are thread-affine and the viewer runs
	/// its windows on more than one thread.</summary>
	public static ResourceDictionary CreateWpfResources() => (ResourceDictionary)XamlReader.Parse(Xaml.Value);

	/// <summary>Merges the dark dictionary into <paramref name="element"/> (and the Application on the
	/// same thread, so popups resolve it too). Idempotent per element.</summary>
	public static void ApplyWpf(FrameworkElement element)
	{
		if (element.Resources.Contains(MarkerKey))
		{
			return;
		}
		element.Resources.MergedDictionaries.Add(CreateWpfResources());
		element.Resources[MarkerKey] = true;
		if (element is Window window)
		{
			// Dark immersive title bar on every WPF window (Object Info, log, settings, pickers).
			nint existing = new System.Windows.Interop.WindowInteropHelper(window).Handle;
			if (existing != 0)
			{
				Win32Window.ApplyDarkTitle(existing);
			}
			else
			{
				window.SourceInitialized += (_, _) => Win32Window.ApplyDarkTitle(new System.Windows.Interop.WindowInteropHelper(window).Handle);
			}
		}
		if (Application.Current is { } app && app.Dispatcher.CheckAccess() && !app.Resources.Contains(MarkerKey))
		{
			app.Resources.MergedDictionaries.Add(CreateWpfResources());
			app.Resources[MarkerKey] = true;
		}
	}

	private const string MarkerKey = "ViewerTheme.Dark";
}

using System.Windows;
using System.Windows.Markup;

namespace PlayerEditor
{
    static class Style
    {
        public static ResourceDictionary Load() { return (ResourceDictionary)XamlReader.Parse(Xaml); }
        const string Xaml = @"
<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <SolidColorBrush x:Key='Ink' Color='#1B2433'/><SolidColorBrush x:Key='Soft' Color='#5B677A'/><SolidColorBrush x:Key='Line' Color='#D5DBE5'/>
  <SolidColorBrush x:Key='Back' Color='#EEF1F6'/><SolidColorBrush x:Key='Card' Color='#FFFFFF'/><SolidColorBrush x:Key='Blue' Color='#1D5FD1'/><SolidColorBrush x:Key='Red' Color='#C63D3D'/>
  <Style TargetType='TextBlock'><Setter Property='VerticalAlignment' Value='Center'/></Style>
  <Style x:Key='Base' TargetType='ButtonBase'>
    <Setter Property='Background' Value='#FFFFFF'/><Setter Property='Foreground' Value='{StaticResource Ink}'/><Setter Property='BorderBrush' Value='{StaticResource Line}'/>
    <Setter Property='BorderThickness' Value='1'/><Setter Property='Padding' Value='12,6'/><Setter Property='Cursor' Value='Hand'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ButtonBase'>
      <Border x:Name='b' Background='{TemplateBinding Background}' BorderBrush='{TemplateBinding BorderBrush}' BorderThickness='{TemplateBinding BorderThickness}' CornerRadius='5' Padding='{TemplateBinding Padding}'>
        <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
      <ControlTemplate.Triggers>
        <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Blue}'/></Trigger>
        <Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Blue}'/></Trigger>
        <Trigger Property='IsEnabled' Value='False'><Setter TargetName='b' Property='Opacity' Value='0.45'/></Trigger>
      </ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter>
  </Style>
  <Style TargetType='Button' BasedOn='{StaticResource Base}'/>
  <Style x:Key='Main' TargetType='Button' BasedOn='{StaticResource Base}'><Setter Property='Background' Value='{StaticResource Blue}'/><Setter Property='BorderBrush' Value='{StaticResource Blue}'/><Setter Property='Foreground' Value='White'/><Setter Property='FontWeight' Value='SemiBold'/></Style>
  <Style x:Key='Good' TargetType='ToggleButton' BasedOn='{StaticResource Base}'><Setter Property='Padding' Value='9,4'/><Setter Property='Margin' Value='0,0,6,6'/><Setter Property='Foreground' Value='{StaticResource Soft}'/>
    <Style.Triggers><Trigger Property='IsChecked' Value='True'><Setter Property='Background' Value='{StaticResource Blue}'/><Setter Property='BorderBrush' Value='{StaticResource Blue}'/><Setter Property='Foreground' Value='White'/></Trigger></Style.Triggers></Style>
  <Style x:Key='Bad' TargetType='ToggleButton' BasedOn='{StaticResource Base}'><Setter Property='Padding' Value='9,4'/><Setter Property='Margin' Value='0,0,6,6'/><Setter Property='Foreground' Value='{StaticResource Soft}'/>
    <Style.Triggers><Trigger Property='IsChecked' Value='True'><Setter Property='Background' Value='{StaticResource Red}'/><Setter Property='BorderBrush' Value='{StaticResource Red}'/><Setter Property='Foreground' Value='White'/></Trigger></Style.Triggers></Style>
  <Style TargetType='TextBox'><Setter Property='Padding' Value='6,4'/><Setter Property='BorderBrush' Value='{StaticResource Line}'/><Setter Property='VerticalContentAlignment' Value='Center'/></Style>
  <Style TargetType='ComboBox'><Setter Property='Padding' Value='8,5'/><Setter Property='Background' Value='White'/><Setter Property='Foreground' Value='{StaticResource Ink}'/><Setter Property='BorderBrush' Value='{StaticResource Line}'/><Setter Property='MaxDropDownHeight' Value='420'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ComboBox'><Grid>
      <ToggleButton Focusable='False' ClickMode='Press' IsChecked='{Binding IsDropDownOpen, Mode=TwoWay, RelativeSource={RelativeSource TemplatedParent}}'>
        <ToggleButton.Template><ControlTemplate TargetType='ToggleButton'><Border x:Name='b' Background='{Binding Background, RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderBrush='{Binding BorderBrush, RelativeSource={RelativeSource AncestorType=ComboBox}}' BorderThickness='1' CornerRadius='4'>
          <Path Data='M 0,0 L 4,4 L 8,0' Stroke='{StaticResource Soft}' StrokeThickness='1.5' HorizontalAlignment='Right' VerticalAlignment='Center' Margin='0,0,9,0'/></Border>
          <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Blue}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>
      <ContentPresenter x:Name='t' IsHitTestVisible='False' Content='{TemplateBinding SelectionBoxItem}' ContentTemplate='{TemplateBinding SelectionBoxItemTemplate}' Margin='9,6,22,6' VerticalAlignment='Center'/>
      <Popup x:Name='PART_Popup' Placement='Bottom' IsOpen='{TemplateBinding IsDropDownOpen}' AllowsTransparency='True' Focusable='False'>
        <Border Background='White' BorderBrush='{StaticResource Line}' BorderThickness='1' CornerRadius='4' MinWidth='{Binding ActualWidth, RelativeSource={RelativeSource TemplatedParent}}' MaxHeight='{TemplateBinding MaxDropDownHeight}' Padding='2'><ScrollViewer><ItemsPresenter KeyboardNavigation.DirectionalNavigation='Contained'/></ScrollViewer></Border></Popup></Grid>
      <ControlTemplate.Triggers><Trigger Property='IsEnabled' Value='False'><Setter TargetName='t' Property='Opacity' Value='0.4'/></Trigger><Trigger Property='IsKeyboardFocusWithin' Value='True'><Setter Property='BorderBrush' Value='{StaticResource Blue}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='TabControl'><Setter Property='Background' Value='Transparent'/><Setter Property='BorderThickness' Value='0'/><Setter Property='Padding' Value='0'/></Style>
  <Style TargetType='TabItem'>
    <Setter Property='Foreground' Value='{StaticResource Soft}'/><Setter Property='FontWeight' Value='SemiBold'/>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='TabItem'>
      <Border x:Name='b' Background='Transparent' BorderThickness='0,0,0,3' BorderBrush='Transparent' Padding='14,8' Cursor='Hand'><ContentPresenter ContentSource='Header'/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='BorderBrush' Value='{StaticResource Blue}'/><Setter Property='Foreground' Value='{StaticResource Ink}'/></Trigger>
        <Trigger Property='IsMouseOver' Value='True'><Setter Property='Foreground' Value='{StaticResource Ink}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
  <Style TargetType='ListBoxItem'>
    <Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ListBoxItem'>
      <Border x:Name='b' Background='Transparent' CornerRadius='6' Padding='10,7' Margin='0,0,0,2'><ContentPresenter/></Border>
      <ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='b' Property='Background' Value='#F1F5FC'/></Trigger><Trigger Property='IsSelected' Value='True'><Setter TargetName='b' Property='Background' Value='#DCE8FB'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
</ResourceDictionary>";
    }
}

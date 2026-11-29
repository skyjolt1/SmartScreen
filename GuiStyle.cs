using System.Windows;
using System.Windows.Markup;
namespace SmartScreen;
internal static class GuiStyle
{
    internal static void Apply(System.Windows.Application app){
        var style=(ResourceDictionary)XamlReader.Parse("""
<ResourceDictionary xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml">
 <Style TargetType="Button">
  <Setter Property="Background" Value="#F8FAFC"/>
  <Setter Property="Foreground" Value="#23384B"/>
  <Setter Property="BorderBrush" Value="#C8D6E1"/>
  <Setter Property="BorderThickness" Value="1"/>
  <Setter Property="Padding" Value="12,7"/>
  <Setter Property="MinHeight" Value="32"/>
  <Setter Property="Template">
   <Setter.Value><ControlTemplate TargetType="Button">
    <Border x:Name="surface" Background="{TemplateBinding Background}" BorderBrush="{TemplateBinding BorderBrush}" BorderThickness="{TemplateBinding BorderThickness}" CornerRadius="6" Padding="{TemplateBinding Padding}">
     <ContentPresenter HorizontalAlignment="{TemplateBinding HorizontalContentAlignment}" VerticalAlignment="{TemplateBinding VerticalContentAlignment}" RecognizesAccessKey="True"/>
    </Border>
    <ControlTemplate.Triggers>
     <Trigger Property="IsMouseOver" Value="True"><Setter TargetName="surface" Property="Background" Value="#E3EEF6"/><Setter TargetName="surface" Property="BorderBrush" Value="#7EABC9"/></Trigger>
     <Trigger Property="IsPressed" Value="True"><Setter TargetName="surface" Property="Background" Value="#D1E4F2"/></Trigger>
     <Trigger Property="IsKeyboardFocused" Value="True"><Setter TargetName="surface" Property="BorderBrush" Value="#276EA1"/></Trigger>
     <Trigger Property="IsEnabled" Value="False"><Setter TargetName="surface" Property="Opacity" Value="0.5"/></Trigger>
    </ControlTemplate.Triggers>
   </ControlTemplate></Setter.Value>
  </Setter>
 </Style>
 <Style TargetType="ComboBox"><Setter Property="MinHeight" Value="30"/><Setter Property="Padding" Value="6,3"/><Setter Property="Foreground" Value="#23384B"/></Style>
 <Style TargetType="TextBox"><Setter Property="MinHeight" Value="28"/><Setter Property="Padding" Value="6,3"/><Setter Property="BorderBrush" Value="#C8D6E1"/><Setter Property="Foreground" Value="#23384B"/></Style>
</ResourceDictionary>
""");
        app.Resources.MergedDictionaries.Add(style);
    }
}

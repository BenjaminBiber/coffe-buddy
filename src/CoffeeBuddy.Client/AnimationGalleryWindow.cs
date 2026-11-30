#if DEBUG
using System.Windows;
using System.Windows.Controls;
using CoffeeBuddy.Avatar;
using CoffeeBuddy.Avatar.Rig;
using CoffeeBuddy.Shared;

namespace CoffeeBuddy.Client;

/// <summary>Debug-Fenster: alle Animationen des Default-Rezepts in Schleife (Start mit --gallery).</summary>
public sealed class AnimationGalleryWindow : Window
{
    public AnimationGalleryWindow()
    {
        Title = "Animations-Galerie";
        Width = 900;
        Height = 600;
        var panel = new WrapPanel { Margin = new Thickness(8) };
        var recipe = new AvatarRecipe();
        foreach (var anim in RigCatalog.Anims)
        {
            var cell = new StackPanel { Margin = new Thickness(8) };
            cell.Children.Add(new AvatarView { Recipe = recipe, Animation = anim.Id, Loop = true });
            cell.Children.Add(new TextBlock { Text = $"{anim.Label} ({anim.Fps} fps, {anim.FrameCount} Frames)", HorizontalAlignment = HorizontalAlignment.Center });
            panel.Children.Add(cell);
        }
        Content = new ScrollViewer { Content = panel };
    }
}
#endif

using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>A tile of the Bibliothèques panel.</summary>
public sealed class LibraryTileVm(Library library)
{
    public Library Library => library;
    public string Name => library.Name;
    public Brush Background => Gradients.ForName(library.Name);
}

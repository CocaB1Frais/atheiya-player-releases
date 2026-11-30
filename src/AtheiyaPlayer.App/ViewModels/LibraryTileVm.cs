using System.ComponentModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>A tile of the Bibliothèques panel: a colour gradient, then the backdrop of a random title once it has loaded.</summary>
public sealed class LibraryTileVm(Library library) : INotifyPropertyChanged
{
    ImageSource? image;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Library Library => library;
    public string Name => library.Name;
    public Brush Background => Gradients.ForName(library.Name);

    public ImageSource? Image
    {
        get => image;
        set { image = value; PropertyChanged?.Invoke(this, new(nameof(Image))); }
    }
}

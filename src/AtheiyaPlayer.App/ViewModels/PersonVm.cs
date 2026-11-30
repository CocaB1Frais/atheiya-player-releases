using System.ComponentModel;
using AtheiyaPlayer.Core;
using AtheiyaPlayer_App.Theme;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AtheiyaPlayer_App.ViewModels;

/// <summary>One person of the cast and crew. Without a photo: a coloured circle with the initials.</summary>
public sealed class PersonVm(Person person) : INotifyPropertyChanged
{
    ImageSource? image;

    public event PropertyChangedEventHandler? PropertyChanged;

    public Person Person => person;
    public string Name => person.Name;
    public string Role => person.Role ?? person.Type;
    public Brush Placeholder => Gradients.ForName(person.Name);
    public string Initials => string.Concat(person.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    public Visibility NoImageVisibility => image is null ? Visibility.Visible : Visibility.Collapsed;

    public ImageSource? Image
    {
        get => image;
        set
        {
            image = value;
            PropertyChanged?.Invoke(this, new(nameof(Image)));
            PropertyChanged?.Invoke(this, new(nameof(NoImageVisibility)));
        }
    }
}

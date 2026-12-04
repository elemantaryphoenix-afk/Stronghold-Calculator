using CommunityToolkit.Mvvm.ComponentModel;
using StrongholdTracker.Models;

namespace StrongholdTracker.ViewModels;

/// <summary>Wraps a world so that renaming updates the world selection.</summary>
public sealed class WorldItemViewModel : ObservableObject
{
    public World Model { get; }

    public WorldItemViewModel(World model) => Model = model;

    public string Name
    {
        get => Model.Name;
        set
        {
            if (Model.Name == value) return;
            Model.Name = value;
            OnPropertyChanged();
        }
    }

    public override string ToString() => Name;
}

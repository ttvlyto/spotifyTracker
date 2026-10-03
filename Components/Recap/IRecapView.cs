namespace SpotifyTracker.Components.Recap;

// A recap card's view: a component with a Model parameter of the card's model type.
public interface IRecapView<TModel>
{
    TModel Model { get; set; }
}

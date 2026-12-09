namespace AvaloniaUniversal.Sdk;

public interface IPrototypePage
{
    object Model { get; }
    UiPage Build();
}

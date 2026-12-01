namespace TideEcho
{
    public interface IInteractable
    {
        string DisplayName { get; }
        void Interact(PlayerController2D player);
    }
}

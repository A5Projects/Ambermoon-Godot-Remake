public partial class Expedition
{
    public override void _ExitTree()
    {
        if (GetWindow() is { } window)
        {
            window.SizeChanged -= ResizeCellarView;
            window.FocusEntered -= OnWindowFocusGained;
            window.FocusExited -= OnWindowFocusLost;
        }
        if (_preferences != null)
        {
            _preferences.Bindings.Changed -= RefreshInteractHint;
            _preferences.Bindings.Changed -= RefreshQuickMouseHint;
        }
        InventoryState.ExtraCarryKg = 0;
    }
}

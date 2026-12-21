namespace ScnLauncher.Services
{
    /// <summary>
    /// 3.13 beta2: decides when the main window's top-right close badge is shown.
    /// Shown whenever the main window has focus, or (in Edit mode) whenever the Settings panel has focus.
    /// </summary>
    public static class CloseBadgeVisibility
    {
        /// <summary>Returns true when the main window's top-right close badge should be visible.</summary>
        public static bool ShouldShow(bool mainActive, bool editMode, bool panelActive) =>
            mainActive || (editMode && panelActive);
    }
}

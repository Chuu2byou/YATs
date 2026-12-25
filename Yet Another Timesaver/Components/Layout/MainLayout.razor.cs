using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace Yet_Another_Timesaver.Components.Layout;

/// <summary>Wraps page content in an ErrorBoundary, so a stray exception on one page doesn't crash the whole circuit.</summary>
public partial class MainLayout : LayoutComponentBase
{
    private ErrorBoundary? errorBoundary;

    // Clears a previously caught error on every navigation, so a new page doesn't stay stuck
    // showing the old page's fallback UI
    protected override void OnParametersSet()
    {
        errorBoundary?.Recover();
    }

    private void Recover()
    {
        errorBoundary?.Recover();
    }
}

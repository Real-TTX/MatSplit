using Microsoft.AspNetCore.Html;

namespace MatSplit.Web.Ui;

/// <summary>
/// Collector used by ms-button-row and ms-actions. ms-button registers itself
/// here so the parent can enforce the button order positive to negative
/// (primary, secondary, spacer, danger and the way out) regardless of the markup order.
/// </summary>
public sealed class MsButtonRowContext
{
    public List<IHtmlContent> Primary { get; } = [];

    public List<IHtmlContent> Secondary { get; } = [];

    public List<IHtmlContent> Danger { get; } = [];

    /// <summary>The way out at the far end (<c>mat-btn--end</c>, "Abbrechen"), after the spacer and the danger buttons.</summary>
    public List<IHtmlContent> End { get; } = [];

    /// <summary>True when something stands after the spacer.</summary>
    public bool HasTail => Danger.Count > 0 || End.Count > 0;

    public void Add(MsButtonKind kind, IHtmlContent content, bool end = false)
    {
        if (end)
        {
            End.Add(content);
            return;
        }

        switch (kind)
        {
            case MsButtonKind.Primary:
                Primary.Add(content);
                break;
            case MsButtonKind.Danger:
                Danger.Add(content);
                break;
            default:
                Secondary.Add(content);
                break;
        }
    }
}

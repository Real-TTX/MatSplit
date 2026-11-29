using Microsoft.AspNetCore.Html;

namespace MatSplit.Web.Ui;

/// <summary>
/// Collector of a <c>ms-form wizard="true"</c>: its <c>ms-wizard-step</c> children register here, so the form can draw the
/// bar of the steps and the status line above them, and a <c>ms-button wizard="…"</c> says that the page writes its own
/// buttons (then the form draws none).
/// </summary>
public sealed class MsWizardContext
{
    public MsWizardContext(string formId) => FormId = formId;

    /// <summary>Id of the wizard form, the prefix of the ids of its steps.</summary>
    public string FormId { get; }

    public List<MsWizardStep> Steps { get; } = [];

    /// <summary>True when a ms-button with a wizard role is written inside the form.</summary>
    public bool HasButtons { get; set; }
}

/// <summary>One step of a wizard as its ms-wizard-step described it.</summary>
public sealed record MsWizardStep(string Label, bool Optional, IHtmlContent Html);

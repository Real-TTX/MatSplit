namespace MatSplit.Web.Ui;

/// <summary>
/// One option of a <c>ms-field</c> of type choices (a card to choose), radio (a radio with a line of explanation) or a picker
/// select (a name with a description and a picture): the posted <see cref="Value"/>, the <see cref="Label"/> in bold, an
/// optional <see cref="Hint"/> under it and an optional <see cref="Icon"/>.
/// </summary>
public sealed record MsChoice(string Value, string Label, string? Hint = null, string? Icon = null, bool Disabled = false);

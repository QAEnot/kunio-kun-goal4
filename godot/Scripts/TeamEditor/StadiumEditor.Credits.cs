using Godot;
using Kunio.Game.Content.Packs;

namespace Kunio.Client.TeamEditor;

public partial class StadiumEditor
{
    private ConfirmationDialog? _credits;
    private LineEdit _author = null!;
    private TextEdit _description = null!;
    private Label _creditCount = null!;

    private void EditCredits()
    {
        if (_credits == null)
        {
            _credits = new ConfirmationDialog
            {
                Title = L("Об арене", "About the stadium"), OkButtonText = L("Применить", "Apply")
            };
            AddChild(_credits);
            var form = new VBoxContainer { CustomMinimumSize = new Vector2(460, 270) };
            _credits.AddChild(form);
            form.AddChild(new Label { Text = L("Автор", "Author") });
            _author = new LineEdit { MaxLength = StadiumFile.AuthorLimit,
                PlaceholderText = L("Имя или псевдоним", "Name or alias") };
            form.AddChild(_author);
            form.AddChild(new Label { Text = L("Описание", "Description") });
            _description = new TextEdit { SizeFlagsVertical = SizeFlags.ExpandFill,
                WrapMode = TextEdit.LineWrappingMode.Boundary,
                PlaceholderText = L("История арены, особенности, благодарности…", "History, features, acknowledgements…") };
            form.AddChild(_description);
            _creditCount = new Label { ClipText = true };
            form.AddChild(_creditCount);
            _description.TextChanged += CountCredits;
            _author.TextChanged += _ => CountCredits();
            _credits.Confirmed += ApplyCredits;
        }
        _author.Text = _draft.Author;
        _description.Text = _draft.Description;
        _description.ClearUndoHistory();
        CountCredits();
        _credits.PopupCentered();
        _author.GrabFocus();
    }

    private void CountCredits()
    {
        bool valid = StadiumFile.ValidCredits(_author.Text, _description.Text);
        _credits!.GetOkButton().Disabled = !valid;
        _creditCount.Modulate = valid ? EditorTheme.Muted : new Color("ffac8c");
        _creditCount.Text = $"{_description.Text.Length} / {StadiumFile.DescriptionLimit}   •   " + (valid
            ? L("Оба поля необязательны и войдут в ZIP.", "Both fields are optional and included in ZIP.")
            : L("Проверьте длину и уберите табуляцию.", "Check length and remove tabs."));
    }

    private void ApplyCredits()
    {
        var next = _draft with { Author = _author.Text.Trim(), Description = _description.Text.Trim() };
        if (next == _draft || !StadiumFile.ValidCredits(next.Author, next.Description)) return;
        Snapshot();
        _draft = next;
        Edit();
    }
}

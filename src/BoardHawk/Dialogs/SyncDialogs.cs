using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BoardHawk.Dialogs;

/// <summary>Shows a new account's recovery key once, with Copy and Save buttons.</summary>
public sealed class RecoveryKeyDialog : DialogBase
{
    public RecoveryKeyDialog(string recoveryKey) : base("Save your recovery key", 520)
    {
        Body.Children.Add(Label("If you forget your sync password, this key is the only way back into your boards on the server. Nobody else can reset it, not even the person who runs the server."));
        var key = new TextBox
        {
            Text = recoveryKey, IsReadOnly = true, FontFamily = new FontFamily("Consolas"), FontSize = 18, Padding = new Thickness(12, 10, 12, 10),
            Margin = new Thickness(0, 6, 0, 10), HorizontalContentAlignment = HorizontalAlignment.Center,
        };
        Body.Children.Add(key);
        var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
        row.Children.Add(Ui.Ghost("", "Copy", () => { try { Clipboard.SetText(recoveryKey); } catch { } }));
        row.Children.Add(Ui.Ghost("", "Save as a file…", () =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "Text file (*.txt)|*.txt", FileName = "BoardHawk recovery key.txt" };
            if (dlg.ShowDialog(this) == true)
                System.IO.File.WriteAllText(dlg.FileName, $"BoardHawk sync recovery key\r\n\r\n{recoveryKey}\r\n\r\nKeep this somewhere safe. It resets your sync password if you forget it.\r\n");
        }).Also(b => b.Margin = new Thickness(8, 0, 0, 0)));
        Body.Children.Add(row);
        Body.Children.Add(Hint("Write it down or save it somewhere safe, away from this PC (a password manager is ideal)."));
        AddButton("I've saved it", primary: true);
    }
}

/// <summary>Forgot the sync password: username, recovery key and a new password.</summary>
public sealed class SyncRecoverDialog : DialogBase
{
    private readonly TextBox _user, _key;
    private readonly PasswordBox _pass, _again;
    private readonly TextBlock _error;
    public string Username => _user.Text.Trim();
    public string RecoveryKey => _key.Text.Trim();
    public string NewPassword => _pass.Password;

    public SyncRecoverDialog(string username) : base("Reset your sync password", 480)
    {
        Body.Children.Add(Label("Your recovery key unlocks your boards on the server and sets a new password. Your other PCs will need to sign in with the new one."));
        Body.Children.Add(Header("Username"));
        _user = new TextBox { Text = username ?? "" };
        Body.Children.Add(_user);
        Body.Children.Add(Header("Recovery key"));
        _key = new TextBox { FontFamily = new FontFamily("Consolas"), CharacterCasing = CharacterCasing.Upper, ToolTip = "Like ABCD-EFGH-… (32 letters and numbers)" };
        Body.Children.Add(_key);
        Body.Children.Add(Header("New password"));
        _pass = new PasswordBox();
        Body.Children.Add(_pass);
        Body.Children.Add(Header("Type it again"));
        _again = new PasswordBox();
        Body.Children.Add(_again);
        _error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        _error.SetResourceReference(TextBlock.ForegroundProperty, "DangerText");
        Body.Children.Add(_error);
        AddButton("Reset password", primary: true, onClick: () =>
        {
            string problem = Username.Length == 0 ? "Enter your username." :
                BoardHawk.Sync.SyncCrypto.ParseRecoveryKey(RecoveryKey) == null ? "That isn't a recovery key. It looks like ABCD-EFGH-… (32 letters and numbers)." :
                _pass.Password.Length < 8 ? "Use at least 8 characters for your password." :
                _pass.Password != _again.Password ? "The two passwords don't match." : null;
            if (problem != null) { _error.Text = problem; _error.Visibility = Visibility.Visible; return; }
            DialogResult = true;
        });
        AddButton("Cancel", cancel: true);
        Loaded += (_, _) => (_user.Text.Length == 0 ? (Control)_user : _key).Focus();
    }
}

/// <summary>Change the sync password (current and new).</summary>
public sealed class SyncPasswordDialog : DialogBase
{
    private readonly PasswordBox _current, _next, _again;
    private readonly TextBlock _error;
    public string Current => _current.Password;
    public string Next => _next.Password;

    public SyncPasswordDialog() : base("Change sync password", 440)
    {
        Body.Children.Add(Label("Your boards stay encrypted the same way; only the password that unlocks them changes. Your other PCs will need to sign in again."));
        Body.Children.Add(Header("Current password"));
        _current = new PasswordBox();
        Body.Children.Add(_current);
        Body.Children.Add(Header("New password"));
        _next = new PasswordBox();
        Body.Children.Add(_next);
        Body.Children.Add(Header("Type it again"));
        _again = new PasswordBox();
        Body.Children.Add(_again);
        _error = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 10, 0, 0), Visibility = Visibility.Collapsed };
        _error.SetResourceReference(TextBlock.ForegroundProperty, "DangerText");
        Body.Children.Add(_error);
        AddButton("Change password", primary: true, onClick: () =>
        {
            string problem = _current.Password.Length == 0 ? "Enter your current password." :
                _next.Password.Length < 8 ? "Use at least 8 characters for your new password." :
                _next.Password != _again.Password ? "The two new passwords don't match." : null;
            if (problem != null) { _error.Text = problem; _error.Visibility = Visibility.Visible; return; }
            DialogResult = true;
        });
        AddButton("Cancel", cancel: true);
        Loaded += (_, _) => _current.Focus();
    }
}

/// <summary>Signing in on a PC that already has boards, to an account that has boards too: combine or replace.</summary>
public sealed class SyncMergeDialog : DialogBase
{
    public bool UseServerOnly { get; private set; }

    public SyncMergeDialog(int localBoards) : base("Your account already has boards", 520)
    {
        Body.Children.Add(Label($"This PC has {localBoards} board{(localBoards == 1 ? "" : "s")}, and your account on the server has boards from another PC. What should BoardHawk do?"));
        Body.Children.Add(Ui.ChoiceTile("merge", "Combine them (recommended)", "Every board from this PC and the server ends up on both. If the same board was changed in both places, the newest change wins.", true, () => UseServerOnly = false, 460));
        Body.Children.Add(Ui.ChoiceTile("merge", "Use the server's boards", "This PC switches to your account's boards. A copy of what's here now is saved to Documents\\BoardHawk backups first.", false, () => UseServerOnly = true, 460));
        AddButton("Continue", primary: true);
    }
}

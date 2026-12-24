using System.Security.Cryptography;
using System.Text;
namespace Orpheus;

public partial class MainWindow
{
    string TokenFile => Path.Combine(db.Folder, "tmdb.bin");
    string? ReadToken()
    {
        try
        {
            if (File.Exists(TokenFile)) return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(TokenFile), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception) { return null; }
        return Environment.GetEnvironmentVariable("ORPHEUS_TMDB_TOKEN");
    }
    void Credentials(TextBlock status)
    {
        var input = new PasswordBox { Padding = new(10), Margin = new(4), Background = Brushes.Transparent, Foreground = Brushes.White, CaretBrush = Brushes.White };
        AutomationProperties.SetName(input, "TMDB API read access token");
        Panel.Children.Add(Text("API read access token • protected by Windows", 14)); Panel.Children.Add(input);
        Panel.Children.Add(Row(Btn("Save token", () =>
        {
            var value = input.Password.Trim(); input.Clear();
            if (value == "" || value.Any(char.IsWhiteSpace)) { status.Text = "Enter a valid read access token."; return; }
            try
            {
                var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(TokenFile + ".new", bytes); File.Move(TokenFile + ".new", TokenFile, true);
                status.Text = "Token stored for this Windows user. Test the connection below.";
            }
            catch (Exception) { status.Text = "Windows could not save the token."; }
        }), Btn("Forget saved token", () =>
        {
            try { File.Delete(TokenFile); status.Text = ReadToken() == null ? "Saved token removed." : "The environment token is still configured."; }
            catch (Exception) { status.Text = "Could not remove the saved token."; }
        })));
    }
}

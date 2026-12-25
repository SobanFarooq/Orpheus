using System.Security.Cryptography;
using System.Text;
namespace Orpheus;

public partial class MainWindow
{
    string? ReadToken(string source)
    {
        var file = Path.Combine(db.Folder, source + ".bin");
        try
        {
            if (File.Exists(file)) return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(file), null, DataProtectionScope.CurrentUser));
        }
        catch (Exception) { return null; }
        return Environment.GetEnvironmentVariable(source == "tmdb" ? "ORPHEUS_TMDB_TOKEN" : "ORPHEUS_FANART_KEY");
    }

    void ArtworkSources()
    {
        ShowSheet("Online artwork sources");
        Panel.Children.Add(Text("Optional keys unlock more Full HD backdrops. Windows protects saved keys for this user. Private sessions stay offline.", 14));
        Credentials("tmdb", "TMDB API read access token");
        Credentials("fanart", "fanart.tv project API key");
        Panel.Children.Add(Text("This product uses the TMDB API but is not endorsed or certified by TMDB.", 13));
        Footer.Children.Add(Btn("Back to Settings", Settings));
    }

    void Credentials(string source, string label)
    {
        var file = Path.Combine(db.Folder, source + ".bin");
        var status = Text(ReadToken(source) == null ? "Not configured" : "Configured", 13);
        Panel.Children.Add(Text(label, 17));
        Panel.Children.Add(status);
        var input = new PasswordBox { Padding = new(10), Margin = new(4), Background = Brushes.Transparent, Foreground = Brushes.White, CaretBrush = Brushes.White };
        AutomationProperties.SetName(input, label);
        Panel.Children.Add(input);
        Panel.Children.Add(Row(Btn("Save", () =>
        {
            var value = input.Password.Trim(); input.Clear();
            if (value == "" || value.Any(char.IsWhiteSpace)) { status.Text = "Enter a key without spaces."; return; }
            try
            {
                var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(value), null, DataProtectionScope.CurrentUser);
                File.WriteAllBytes(file + ".new", bytes); File.Move(file + ".new", file, true);
                status.Text = "Saved. Reopen Artwork Studio to search.";
            }
            catch (Exception) { status.Text = "Windows could not save the key."; }
        }), Btn("Remove", () =>
        {
            try { File.Delete(file); status.Text = ReadToken(source) == null ? "Saved key removed." : "The environment key is still configured."; }
            catch (Exception) { status.Text = "Could not remove the saved token."; }
        })));
    }
}

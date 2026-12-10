using System.Globalization;
using CoworkingManager.Data;
using CoworkingManager.Services;
using CoworkingManager.UI;

namespace CoworkingManager;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        var culture = new CultureInfo("uk-UA");
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.CurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.CurrentUICulture = culture;
        Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.ThreadException += (_, e) => Msg.Warn("Неочікувана помилка: " + e.Exception.Message);
        try
        {
            Db.Init();
            AppSettings.Load();
        }
        catch (Exception ex)
        {
            Msg.Warn("Не вдалося відкрити базу даних.\n" + ex.Message);
            return;
        }
        Application.Run(new MainForm());
    }
}

using System.Text.Json;
using CoworkingManager.Data;

namespace CoworkingManager.Services;

/// <summary>Налаштування інтерфейсу, які зберігаються між запусками.</summary>
public class AppSettings
{
    public string Theme { get; set; } = "Ліс";
    public string StartPage { get; set; } = "Огляд";
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 780;
    public bool Maximized { get; set; }

    public static AppSettings Current { get; private set; } = new();
    private static string FilePath => Path.Combine(Db.Folder, "settings.json");

    public static void Load()
    {
        try
        {
            if (File.Exists(FilePath))
                Current = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch (JsonException) { Current = new(); }   // пошкоджений файл – стандартні значення
    }

    public void Save() => File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
}

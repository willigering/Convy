using System.IO;
using System.IO.Pipes;
using System.Text;
using Microsoft.Win32;

namespace Convy.App.Infrastructure;

/// <summary>Rechtsklick-Eintrag "Mit Convy umwandeln" im Explorer (nur HKCU, ohne Administratorrechte) und Weitergabe an die laufende Instanz.</summary>
internal static class ShellIntegration
{
    const string PipeName = "GeringDigital.Convy.open";
    static readonly string[] Kinds = ["video", "audio", "image"];

    public static void Register(string exePath)
    {
        foreach (var kind in Kinds)
        {
            try
            {
                using var k = Registry.CurrentUser.CreateSubKey($@"Software\Classes\SystemFileAssociations\{kind}\shell\Convy", true);
                if (k is null) continue;
                k.SetValue("", "Mit Convy umwandeln");
                k.SetValue("Icon", "\"" + exePath + "\"");
                using var c = k.CreateSubKey("command", true);
                c?.SetValue("", "\"" + exePath + "\" --open \"%1\"");
            }
            catch (Exception ex) { Log.Error("Rechtsklick-Eintrag konnte nicht gesetzt werden.", ex); }
        }
    }

    public static bool SendToRunning(string path)
    {
        try
        {
            using var c = new NamedPipeClientStream(".", PipeName, PipeDirection.Out);
            c.Connect(2000);
            var bytes = Encoding.UTF8.GetBytes(path);
            c.Write(bytes, 0, bytes.Length);
            c.Flush();
            return true;
        }
        catch (Exception ex) { Log.Error("Weitergabe an laufende Instanz fehlgeschlagen.", ex); return false; }
    }

    public static void Listen(Action<string> onPath)
    {
        var t = new Thread(() =>
        {
            while (true)
            {
                try
                {
                    using var s = new NamedPipeServerStream(PipeName, PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.None);
                    s.WaitForConnection();
                    using var ms = new MemoryStream();
                    s.CopyTo(ms);
                    var path = Encoding.UTF8.GetString(ms.ToArray()).Trim();
                    if (path.Length > 0) onPath(path);
                }
                catch (Exception ex) { Log.Error("Pipe-Fehler.", ex); Thread.Sleep(1000); }
            }
        }) { IsBackground = true, Name = "Convy-Pipe" };
        t.Start();
    }
}

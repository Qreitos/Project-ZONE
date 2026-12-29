using System;
using System.Collections;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

partial class MovementConsole
{
    static readonly string Root = AppDomain.CurrentDomain.BaseDirectory;

    static void Check(string file, string expected)
    {
        using (var stream = File.OpenRead(Path.Combine(Root, file)))
        using (var hash = SHA256.Create())
            if (BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", "").ToLowerInvariant() != expected)
                throw new InvalidDataException();
    }

    static string ReadValue(string label)
    {
        while (true)
        {
            Console.Write(label + "  ");
            var digits = new StringBuilder();
            while (true)
            {
                var key = Console.ReadKey(true);
                if (key.Key == ConsoleKey.Escape) throw new OperationCanceledException();
                if (key.Key == ConsoleKey.Enter) break;
                if (key.Key == ConsoleKey.Backspace && digits.Length > 0)
                {
                    digits.Length--;
                    Console.Write("\b \b");
                    if (digits.Length > 0 && digits.Length % 4 == 0) Console.Write("\b \b");
                }
                else if (Uri.IsHexDigit(key.KeyChar) && digits.Length < 33)
                {
                    if (digits.Length > 0 && digits.Length % 4 == 0) Console.Write(" ");
                    digits.Append(key.KeyChar);
                    Console.Write("*");
                }
            }
            Console.WriteLine();
            Guid id;
            if (Guid.TryParseExact(digits.ToString(), "N", out id) && id != Guid.Empty)
                return id.ToString("D");
            Console.WriteLine("Zadaj 8 skupin po 4 znaky, potom Enter.");
        }
    }

    internal static ProcessStartInfo Configure(string app, string room, string ticket, bool manual)
    {
        var info = new ProcessStartInfo(Path.Combine(Root, "Zone.exe"),
            "-net003 " + (manual ? "-manualMovement " : "") +
            "-screen-fullscreen 0 -screen-width 1280 -screen-height 720 -logFile -");
        info.WorkingDirectory = Root;
        info.UseShellExecute = false;
        info.RedirectStandardOutput = info.RedirectStandardError = true;
        foreach (string key in new ArrayList(info.EnvironmentVariables.Keys))
            if (key.StartsWith("NET00", StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith("PHOTON_", StringComparison.OrdinalIgnoreCase))
                info.EnvironmentVariables.Remove(key);
        info.EnvironmentVariables["PHOTON_FUSION_APP_ID"] = app;
        info.EnvironmentVariables["NET001_ROOM"] = room;
        info.EnvironmentVariables["NET001_TICKET"] = ticket;
        return info;
    }

    internal sealed class Evidence
    {
        static readonly Regex Metrics = new Regex(
            @"^ZONE NET003 slot=[01] predicted=[0-9]+ presented=[0-9]+ lead=[0-9]+ replayed=[0-9]+" +
            @" corrections=[0-9]+ maxMm=[0-9]+ converged=[0-9]+ smooth=[0-9]+ samples=[0-9]+" +
            @" minMs=[0-9]+ maxMs=[0-9]+ delayErrors=[0-9]+ visible=[0-9]+ blended=[0-9]+$");
        const string Interval = @"-?[0-9]{1,10}(?:\.\.-?[0-9]{1,10})?";
        static readonly Regex Trace = new Regex(
            @"^ZONE NET003 trace=[01] startup=[0-9]{1,10} gap=[0-9]{1,10} stop=[0-9]{1,10} mixed=[0-9]{1,10}" +
            @" clean=[0-9]{1,10} unknown=[0-9]{1,10} peakTick=-?[0-9]{1,10} adjusted=(?:none|" + Interval +
            "(?:," + Interval + @"){0,31}(?:,more)?)$");
        static readonly Regex Inputs = new Regex(
            @"^ZONE NET003 input=[01] commands=[0-9]{1,10} created=" + Interval +
            "(?:," + Interval + @"){0,31}(?:,more)?$");
        bool ready, passed;
        string stats, trace, inputs, failure;

        internal void Read(string raw)
        {
            lock (this)
            {
                string line = raw.Trim();
                if (line == "ZONE NET003 ready=Client rate=30") ready = true;
                if (line == "ZONE NET003 passed=Client") passed = true;
                if (line.Length < 512 && Metrics.IsMatch(line)) stats = line;
                if (line.Length < 1024 && Trace.IsMatch(line)) trace = line;
                if (line.Length < 1024 && Inputs.IsMatch(line)) inputs = line;
                if (line.StartsWith("ZONE NET003 failed=") || line.Contains("Exception:") ||
                    line.Contains("Assertion failed")) failure = "Chyba hry";
            }
        }

        internal void ReadFailed() { lock (this) failure = "Chyba citania vystupu"; }

        internal bool Finish(int code, out string report)
        {
            lock (this)
            {
                bool ok = code == 0 && ready && passed && failure == null && stats != null && trace != null &&
                    stats["ZONE NET003 slot=".Length] == trace["ZONE NET003 trace=".Length] &&
                    inputs != null && inputs["ZONE NET003 input=".Length] == trace["ZONE NET003 trace=".Length];
                report = (stats ?? "Bez merania") + Environment.NewLine +
                    (trace ?? "Bez diagnostiky") + Environment.NewLine +
                    (inputs ?? "Bez vstupov") + Environment.NewLine +
                    (ok ? "passed=Client rate=30" : "CHYBA " + (failure ?? "Neuplny vysledok")) + " exit=" + code;
                return ok;
            }
        }
    }

    internal static bool Run(ProcessStartInfo info, out string report)
    {
        var evidence = new Evidence();
        using (var player = new Process { StartInfo = info })
        {
            int closed = 0;
            DataReceivedEventHandler consume = (s, e) =>
            {
                if (e.Data == null) Interlocked.Increment(ref closed);
                else
                {
                    try { evidence.Read(e.Data); }
                    catch (Exception) { evidence.ReadFailed(); }
                }
            };
            player.OutputDataReceived += consume;
            player.ErrorDataReceived += consume;
            if (!player.Start()) throw new InvalidOperationException();
            try
            {
                player.BeginOutputReadLine();
                player.BeginErrorReadLine();
                if (!player.WaitForExit(170000)) throw new TimeoutException();
                SpinWait.SpinUntil(() => Volatile.Read(ref closed) == 2, 2000);
                return evidence.Finish(player.ExitCode, out report);
            }
            finally
            {
                if (!player.HasExited) player.Kill();
            }
        }
    }

    static int Start(string[] args)
    {
        bool manual = args.Length == 1 && args[0] == "--manual";
        if (args.Length != 0 && !manual) throw new ArgumentException();
        CheckBuild();
        if (Console.IsInputRedirected) throw new InvalidOperationException();
        Console.WriteLine("NET-003 Predikcia R2 OK. " + (manual ? "Rucna skuska" : "Automaticka skuska"));
        Console.WriteLine("Vstupy su skryte. Potvrdzuj Enterom, Esc ukonci zadavanie.");
        string app = ReadValue("Fusion 2 App ID");
        string room = ReadValue("1. Miestnost");
        string ticket = ReadValue("2. Listok Windows");
        Console.WriteLine(manual ? "Klikni do okna hry. Esc uvolni mys." : "Pockaj na automaticke ukoncenie hry.");
        string report;
        bool ok = Run(Configure(app, room, ticket, manual), out report);
        Console.WriteLine(report);
        return ok ? 0 : 1;
    }

    static int Main(string[] args)
    {
        int result;
        try { result = Start(args); }
        catch (OperationCanceledException) { return 2; }
        catch (Exception ex) { Console.WriteLine("CHYBA " + ex.GetType().Name); result = 1; }
        if (!Console.IsInputRedirected)
        {
            Console.WriteLine("Po zapisani vysledku stlac Enter.");
            Console.ReadLine();
        }
        return result;
    }
}

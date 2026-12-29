using System;

class ConsoleTests
{
    static void Check(bool ok)
    {
        if (!ok) throw new Exception("Console test failed");
    }

    static void Main()
    {
        Environment.SetEnvironmentVariable("NET001_TICKET_A", "synthetic");
        Environment.SetEnvironmentVariable("NET001_TICKET_B", "synthetic");
        var start = MovementConsole.Configure("app-secret", "test-room", "test-ticket", false);
        Check(!start.EnvironmentVariables.ContainsKey("NET001_TICKET_A"));
        Check(!start.EnvironmentVariables.ContainsKey("NET001_TICKET_B"));
        Check(start.EnvironmentVariables["NET001_TICKET"] == "test-ticket");
        Check(!start.Arguments.Contains("test-ticket") && !start.Arguments.Contains("app-secret"));
        Check(!start.Arguments.Contains("-manualMovement"));
        Check(MovementConsole.Configure("a", "b", "c", true).Arguments.Contains("-manualMovement"));
        string report;
        var probe = new MovementConsole.Evidence();
        probe.Read("ZONE NET003 ready=Client rate=30");
        probe.Read("ZONE NET003 passed=Client");
        const string metrics = "ZONE NET003 slot=1 predicted=5 presented=6 lead=1 replayed=1 corrections=1" +
            " maxMm=90 converged=8 smooth=12 samples=77 minMs=33 maxMs=67 delayErrors=0 visible=13 blended=12";
        probe.Read(metrics + " private");
        Check(!probe.Finish(0, out report) && !report.Contains("private"));
        probe.Read(metrics);
        Check(!probe.Finish(0, out report));
        const string trace = "ZONE NET003 trace=1 startup=0 gap=0 stop=1 mixed=0 clean=0 unknown=0 peakTick=123 adjusted=123";
        probe.Read(trace + " private");
        probe.Read(trace.Replace("peakTick=123", "peakTick=12345678901"));
        Check(!probe.Finish(0, out report) && !report.Contains("private"));
        probe.Read(trace.Replace("trace=1", "trace=0"));
        Check(!probe.Finish(0, out report));
        probe.Read(trace);
        Check(!probe.Finish(0, out report));
        const string inputs = "ZONE NET003 input=1 commands=42 created=99..140";
        probe.Read(inputs + " private");
        Check(!probe.Finish(0, out report) && !report.Contains("private"));
        probe.Read(inputs.Replace("input=1", "input=0"));
        Check(!probe.Finish(0, out report));
        probe.Read(inputs);
        Check(probe.Finish(0, out report) && report.Contains(metrics) && report.Contains(trace) && report.Contains(inputs));
        Check(!probe.Finish(1, out report));
        probe.Read("NullReferenceException: private");
        Check(!probe.Finish(0, out report) && !report.Contains("private"));
        Console.WriteLine("Console evidence and environment checks passed");
    }
}

using System;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Diagnostics;
using System.IO;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Principal;
using Microsoft.Diagnostics.Tracing.Session;
using Microsoft.Diagnostics.Tracing.Parsers;
using System.Text.Json;
using System.Text.RegularExpressions;
namespace PulseDesk;


public class Meter
{
    public long Down, Up;
    public void Add(long d, long u)
    {
        Down += d;
        Up += u;
    }
    public long Sum => Down + Up;
}
public class AppOrigin
{
    public string Path, Parent, Description;
    public int Pid;
    public DateTime LastSeen;
    public Meter Usage = new();
}
public class Day
{
    public Dictionary<string, List<AppOrigin>> Origins { get; set; } = new();
    public Meter Total { get; set; } = new();
    public Dictionary<string, Meter> Apps { get; set; } = new();
    public Dictionary<string, Meter> Wifi { get; set; } = new();
    public Meter Wan { get; set; } = new();
}
public class LogData
{
    public Dictionary<string, Day> Days { get; set; } = new();
    public List<string> Alerts { get; set; } = new();
    public double Speed { get; set; } = 2; public double Volume { get; set; } = 100;
    public Dictionary<string, string> Names { get; set; } = new();
}

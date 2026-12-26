using System.Diagnostics;
using System.IO;
using Avalonia.Xaml.Interactions.Custom;

namespace HeliumTodo.Desktop.Services;

public sealed class Runlog
{
    public static string? CurrentFile {get; private set;}

    public static void Initialize()
    {
        try
        {
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"HeliumTodo","logs");
            Directory.CreateDirectory(dir);

            foreach(var old in Directory.GetFiles(dir, "run-*.log")
                        .OrderByDescending(File.GetLastAccessTimeUtc).Skip(10))
            {
                try{File.Delete(old);} catch{/*好像删不掉捏~*/ }
            }

            CurrentFile=Path.Combine(dir,$"run-{DateTime.Now:yyyyMMdd_HHmmss_fff}.log");
            var writer=new StreamWriter(CurrentFile,append:false){AutoFlush=true};
            Trace.Listeners.Add(new TextWriterTraceListener(writer));
            Trace.AutoFlush=true;

            Trace.WriteLine("==================================================");
            Trace.WriteLine($"HeliumTodo {typeof(Runlog)}.Assembly.Getname().version");
            Trace.WriteLine("$启动时间：{Datetime.Now:yyyy—MM—dd HH:mm:ss} PID={Environment.ProcessId}");
            Trace.WriteLine($"命令行: {string.Join(' ', Environment.GetCommandLineArgs())}");
            Trace.WriteLine($"环境: .NET {Environment.Version}, {Environment.OSVersion}");
            Trace.WriteLine("==================================================");

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                Trace.WriteLine($"[未处理异常] {e.ExceptionObject}");
            };
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                Trace.WriteLine($"[退出] {DateTime.Now:HH:mm:ss}");
                Trace.Flush();
            };
        }
        catch(Exception ex)
        {
            Debug.WriteLine($"Runlog初始化失败:{ex}");
        }   
    }

    public static void Run(Action run)
    {
        Initialize();
        try
        {
            run();
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"[致命异常] {ex}");
            Trace.Flush();
            throw;
        }
    }   
}
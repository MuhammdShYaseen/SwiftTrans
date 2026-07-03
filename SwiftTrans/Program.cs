// Program.cs
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using QuestPDF.Infrastructure;
using SwiftTrans.SwiftMT103.Service.Impelementation;
using SwiftTrans.SwiftMT103.Service.Interfaces;

namespace SwiftTrans;

public static class Program
{
    public static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;

        QuestPDF.Settings.License = LicenseType.Community;

        var services = new ServiceCollection();
        services.AddLogging(builder =>
        {
            builder.AddConsole();
            builder.SetMinimumLevel(LogLevel.Information);
        });
        services.AddSingleton<ISwiftMt103Parser, SwiftMt103Parser>();
        services.AddSingleton<ISwiftMT103PDFGenerator, SwiftMT103PDFGenerator>();

        await using var serviceProvider = services.BuildServiceProvider();
        var loggerFactory = serviceProvider.GetRequiredService<ILoggerFactory>();
        var logger = loggerFactory.CreateLogger("SwiftTrans.Program");
        var generator = serviceProvider.GetRequiredService<ISwiftMT103PDFGenerator>();

        var outputDirectory = ResolveOutputDirectory(args);
        Directory.CreateDirectory(outputDirectory);

        Console.WriteLine("=== SWIFT MT103 → PDF Generator ===");
        Console.WriteLine($"save directory: {outputDirectory}");
        Console.WriteLine();

        while (true)
        {
            Console.WriteLine("paste the complete SWIFT message, then type END on its own line and press Enter (or type 'exit' to quit):");

            var swift = ReadMultilineInput();
            if (string.IsNullOrWhiteSpace(swift))
            {
                throw new ArgumentException(swift);
            }

            if (string.Equals(swift.Trim(), "exit", StringComparison.OrdinalIgnoreCase))
            {
                Console.WriteLine("done.");
                return 0;
            }

            if (string.IsNullOrWhiteSpace(swift))
            {
                Console.WriteLine("⚠ no text was entered, try again.\n");
                continue;
            }

            try
            {
                logger.LogInformation("start generating PDF from SWIFT MT103");

                var outputPath = await generator.GenerateAsync(outputDirectory, swift);

                logger.LogInformation("file generated successfully: {Path}", outputPath);
                Console.WriteLine($"✅ saved as: {outputPath}\n");
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "failed to generate PDF");
                Console.WriteLine($"❌ error: {ex.Message}\n");
            }

            Console.WriteLine("Do you want to process another file? (y/n)");
            var again = Console.ReadLine();
            if (!string.Equals(again?.Trim(), "y", StringComparison.OrdinalIgnoreCase))
                break;

            Console.WriteLine();
        }

        return 0;
    }

    /// <summary>
    /// يحدد مجلد الحفظ: من الـ args لو موجود، وإلا مجلد Desktop الافتراضي (متوافق مع كل الأنظمة)،
    /// وإلا المجلد الحالي كخيار أخير.
    /// </summary>
    private static string ResolveOutputDirectory(string[] args)
    {
        if (args.Length > 0 && !string.IsNullOrWhiteSpace(args[0]))
            return args[0];

        var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
        if (!string.IsNullOrWhiteSpace(desktop))
            return desktop;

        return Path.Combine(AppContext.BaseDirectory, "output");
    }

    /// <summary>
    /// يقرأ إدخال متعدد الأسطر لحد ما يلاقي سطر فيه "END" بس (Terminator صريح)،
    /// أو لحد EOF لو الإدخال جاي من ملف عن طريق redirection.
    /// رسائل SWIFT بتحتوي على أسطر فاضية طبيعية بين البلوكات، فمينفعش نعتمد
    /// على "سطرين فاضيين" كعلامة نهاية لأنها بتقطع الرسالة بدري.
    /// </summary>
    private static string ReadMultilineInput()
    {
        var lines = new List<string>();
        const string Terminator = "END";

        while (true)
        {
            var line = Console.ReadLine();

            // EOF - حالة الإدخال المُوجَّه من ملف
            if (line is null)
                break;

            if (string.Equals(line.Trim(), Terminator, StringComparison.OrdinalIgnoreCase))
                break;

            lines.Add(line);
        }

        return string.Join(Environment.NewLine, lines).Trim();
    }
}
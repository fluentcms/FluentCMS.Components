using System.Diagnostics;
using System.Reflection;
using Microsoft.Playwright;

[assembly: AssemblyFixture(typeof(FluentCMS.Components.Browser.Harness.GalleryFixture))]

namespace FluentCMS.Components.Browser.Harness;

// One gallery and one browser for the whole run. The gallery is the built host started as a
// child process on a port the system picks, so nothing here can clash with another run. A test
// class asks for the fixture in its constructor.
public sealed class GalleryFixture : IAsyncLifetime
{
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(60);
    private static readonly TimeSpan InteractiveTimeout = TimeSpan.FromSeconds(30);

    // Only the last lines are kept, for the message when the gallery fails to start.
    private const int LogLines = 30;

    private readonly Queue<string> _log = new(LogLines);
    private Process? _process;
    private IPlaywright? _playwright;

    public Uri BaseAddress { get; private set; } = null!;

    public IBrowser Browser { get; private set; } = null!;

    public async ValueTask InitializeAsync()
    {
        try
        {
            BaseAddress = await StartGalleryAsync();
            _playwright = await Playwright.CreateAsync();
            await KeyboardDriver.RegisterAsync(_playwright);
            Browser = await LaunchAsync();
        }
        catch
        {
            await DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Browser is not null)
        {
            await Browser.CloseAsync();
        }

        _playwright?.Dispose();
        StopGallery();
    }

    // Only a run that compares the visual baselines changes how the browser draws.
    private Task<IBrowser> LaunchAsync() => LaunchAsync(Visual.VisualRun.Skip is null ? Visual.VisualRun.BrowserArguments : null);

    // A browser of its own for a test of what an argument does, whatever the browser of the run was started with.
    public Task<IBrowser> LaunchAsync(IEnumerable<string>? arguments) => RunSettings.BrowserType(_playwright!).LaunchAsync(new BrowserTypeLaunchOptions
    {
        ExecutablePath = RunSettings.BrowserPath,
        Args = arguments,
    });

    // Opens one page of the gallery in a context of its own, in the way the options say, and
    // returns when the page is ready: in an interactive mode, when it has become interactive.
    public async Task<GalleryPage> OpenAsync(RenderMode mode, string path, GalleryOptions? options = null)
    {
        options ??= new GalleryOptions();
        // Firefox keeps one capture of the mouse for all the pages of a browser: while a page drags with the pointer
        // captured, a press in a page of another test can land in it, and a press of its own can be lost. A page that
        // drags gets a browser of its own there.
        IBrowser? own = options.CapturesPointer && RunSettings.Browser == "firefox" ? await LaunchAsync() : null;
        IBrowserContext? context = null;
        try
        {
            context = await NewContextAsync(options, own ?? Browser);
            IPage page = await context.NewPageAsync();
            // A path may bring a query of its own, which the options extend.
            string query = path.Contains('?') && options.Query.Length > 0 ? "&" + options.Query[1..] : options.Query;
            var address = new Uri(BaseAddress, $"{mode.Segment()}/{path}{query}");
            IResponse? response = await page.GotoAsync(address.AbsoluteUri);
            if (response is null || !response.Ok)
            {
                string status = response is null ? "no document response" : $"HTTP {response.Status}";
                throw new InvalidOperationException($"Opening {address} returned {status}.");
            }

            // A redirect that answers with another page is not the page asked for. The fragment is not compared.
            if (!new Uri(response.Url).Equals(address))
            {
                throw new InvalidOperationException($"Opening {address} ended at {response.Url}.");
            }

            await WaitUntilReadyAsync(page, mode);
            if (options.Theme is "light" or "dark")
            {
                await CheckAppearanceAsync(page, "theme", options.Theme, "color-scheme");
            }

            if (options.Direction is not null)
            {
                await CheckAppearanceAsync(page, "direction", options.Direction, "direction");
            }

            if (options.Density is not null)
            {
                string? density = await page.Locator("html").GetAttributeAsync("data-fl-density");
                if (density != options.Density)
                {
                    throw new InvalidOperationException($"{page.Url} density: expected '{options.Density}', got '{density}'.");
                }
            }

            return new GalleryPage(context, page, mode, path, own);
        }
        catch
        {
            // Closing a page's own browser closes its context too.
            if (own is not null)
            {
                await own.CloseAsync();
            }
            else if (context is not null)
            {
                await context.CloseAsync();
            }
            throw;
        }
    }

    // Returns when the document in the page is ready: in an interactive mode, when it has become interactive and the
    // router has put focus on the heading. A page that is a shell of its own carries the same attributes on its shell,
    // since the main region is the shell's.
    public static async Task WaitUntilReadyAsync(IPage page, RenderMode mode)
    {
        string ready = $"[data-render-mode='{mode.Segment()}']" + (mode.IsInteractive() ? "[data-interactive='true']" : "");
        await page.WaitForSelectorAsync(ready, new PageWaitForSelectorOptions { Timeout = (float)InteractiveTimeout.TotalMilliseconds });
        if (mode.IsInteractive())
        {
            // FocusOnNavigate (Selector "h1") focuses the heading through a call that can come after the render that
            // made the page interactive. A key sent before it would lose its focus to the heading (#182, #193).
            try
            {
                await page.WaitForFunctionAsync(
                    "() => { const heading = document.querySelector('h1'); return !heading || document.activeElement === heading; }",
                    null,
                    new PageWaitForFunctionOptions { Timeout = (float)InteractiveTimeout.TotalMilliseconds });
            }
            catch (TimeoutException)
            {
                string active = await page.EvaluateAsync<string>("() => { const el = document.activeElement; return el ? el.localName + (el.id ? '#' + el.id : '') : 'nothing'; }");
                throw new InvalidOperationException($"{page.Url}: the router never put focus on the h1; focus is on {active}.");
            }
        }
    }

    private static async Task CheckAppearanceAsync(IPage page, string name, string expected, string property)
    {
        string actual = await page.EvaluateAsync<string>("property => getComputedStyle(document.documentElement).getPropertyValue(property)", property);
        if (actual != expected)
        {
            throw new InvalidOperationException($"{page.Url} {name}: expected '{expected}', got '{actual}'.");
        }
    }

    // A page with no address, for markup a test sets itself with SetContentAsync.
    public async Task<GalleryPage> OpenBlankAsync(string html, GalleryOptions? options = null)
    {
        IBrowserContext context = await NewContextAsync(options ?? new GalleryOptions(), Browser);
        IPage page = await context.NewPageAsync();
        await page.SetContentAsync(html);
        return new GalleryPage(context, page, null, "");
    }

    private static Task<IBrowserContext> NewContextAsync(GalleryOptions options, IBrowser browser) => browser.NewContextAsync(new BrowserNewContextOptions
    {
        ViewportSize = new ViewportSize { Width = options.Width, Height = options.Height },
        ColorScheme = options.Theme == "dark" ? ColorScheme.Dark : ColorScheme.Light,
        Locale = options.Locale,
        ReducedMotion = options.ReducedMotion ? Microsoft.Playwright.ReducedMotion.Reduce : Microsoft.Playwright.ReducedMotion.NoPreference,
    });

    private async Task<Uri> StartGalleryAsync()
    {
        string targetPath = typeof(GalleryFixture).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "GalleryTargetPath").Value!;
        if (!File.Exists(targetPath))
        {
            throw new FileNotFoundException("The referenced gallery is not built.", targetPath);
        }

        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = Path.GetDirectoryName(targetPath)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        start.ArgumentList.Add(targetPath);
        start.ArgumentList.Add("--urls");
        start.ArgumentList.Add("http://127.0.0.1:0");
        // The host reads its settings from the environment too. What the parent has set for its own hosts (an
        // environment, addresses, logging, startup hooks) would change this one, so none of it is passed on.
        foreach (string name in start.Environment.Keys.Where(InheritedHostSetting).ToList())
        {
            start.Environment.Remove(name);
        }

        // Development, as under dotnet run: the host then finds the static files of the
        // build output through the manifest the build wrote.
        start.Environment["ASPNETCORE_ENVIRONMENT"] = "Development";
        start.Environment["DOTNET_ENVIRONMENT"] = "Development";
        // Information logging costs every request a line on the pipe; the suite reads none of it.
        start.Environment["Logging__LogLevel__Default"] = "Warning";
        // The lifetime logger announces the port Kestrel picked, even if the parent logs only warnings.
        start.Environment["Logging__LogLevel__Microsoft.Hosting.Lifetime"] = "Information";
        start.Environment["DOTNET_NOLOGO"] = "1";

        _process = Process.Start(start) ?? throw new InvalidOperationException("The gallery did not start.");
        // Safety net for a test host that ends without disposing the fixture.
        AppDomain.CurrentDomain.ProcessExit += (_, _) => StopGallery();

        var listening = new TaskCompletionSource<Uri>(TaskCreationOptions.RunContinuationsAsynchronously);
        _process.OutputDataReceived += (_, e) => OnLine(e.Data, listening);
        _process.ErrorDataReceived += (_, e) => OnLine(e.Data, listening);
        _process.BeginOutputReadLine();
        _process.BeginErrorReadLine();
        _process.EnableRaisingEvents = true;
        _process.Exited += (_, _) => listening.TrySetException(new InvalidOperationException($"The gallery ended before it listened.{Environment.NewLine}{Log()}"));

        try
        {
            return await listening.Task.WaitAsync(StartTimeout);
        }
        catch (TimeoutException)
        {
            throw new TimeoutException($"The gallery did not listen within {StartTimeout.TotalSeconds:0} seconds.{Environment.NewLine}{Log()}");
        }
    }

    private static bool InheritedHostSetting(string name) =>
        name.StartsWith("ASPNETCORE_", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Kestrel__", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("Logging__", StringComparison.OrdinalIgnoreCase)
        || name.StartsWith("DOTNET_HOSTINGSTARTUP", StringComparison.OrdinalIgnoreCase)
        || name.Equals("DOTNET_ENVIRONMENT", StringComparison.OrdinalIgnoreCase)
        || name.Equals("DOTNET_URLS", StringComparison.OrdinalIgnoreCase)
        || name.Equals("DOTNET_CONTENTROOT", StringComparison.OrdinalIgnoreCase)
        || name.Equals("DOTNET_STARTUP_HOOKS", StringComparison.OrdinalIgnoreCase)
        || name.Equals("URLS", StringComparison.OrdinalIgnoreCase)
        // The host also reads DOTNET_ names as configuration, such as DOTNET_Kestrel__Endpoints__Http__Url.
        || (name.StartsWith("DOTNET_", StringComparison.OrdinalIgnoreCase) && name.Contains("__", StringComparison.Ordinal));

    private void OnLine(string? line, TaskCompletionSource<Uri> listening)
    {
        if (line is null)
        {
            return;
        }

        lock (_log)
        {
            if (_log.Count == LogLines)
            {
                _log.Dequeue();
            }

            _log.Enqueue(line);
        }

        const string marker = "Now listening on: ";
        int at = line.IndexOf(marker, StringComparison.Ordinal);
        if (at >= 0)
        {
            listening.TrySetResult(new Uri(line[(at + marker.Length)..].Trim().TrimEnd('/') + "/"));
        }
    }

    private string Log()
    {
        lock (_log)
        {
            return string.Join(Environment.NewLine, _log);
        }
    }

    private void StopGallery()
    {
        try
        {
            if (_process is { HasExited: false })
            {
                _process.Kill(entireProcessTree: true);
                _process.WaitForExit(10_000);
            }
        }
        catch (InvalidOperationException)
        {
            // Already gone.
        }
    }
}

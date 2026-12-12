using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Gallery.Client;
using Gallery.Components;
using Microsoft.AspNetCore.Mvc;

// The gallery names its culture instead of taking the machine's or the browser's, so that the text a component prints is the
// same in the static, server and client renderings. A host picks its own culture and gives its server and its client the same.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo("en-US");

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddFluentCmsComponents();
builder.Services.AddRazorComponents()
    .AddInteractiveServerComponents()
    .AddInteractiveWebAssemblyComponents();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseWebAssemblyDebugging();
}

// A render mode is a base of the application: /static/tokens, /server/tokens and /wasm/tokens
// are the one page "/tokens". App.razor reads the base and sets the mode, so a page never
// names one, and a link to another mode leaves the base and loads a new document.
app.Use((context, next) =>
{
    HttpRequest request = context.Request;
    foreach (GalleryMode mode in GalleryMode.All)
    {
        if (request.Path.StartsWithSegments("/" + mode.Segment, out PathString matched, out PathString rest))
        {
            request.PathBase = request.PathBase.Add(matched);
            request.Path = rest;
            return next(context);
        }
    }

    // An address that names no mode goes to the static one.
    context.Response.Redirect($"{request.PathBase}/{GalleryMode.Static.Segment}{request.Path}{request.QueryString}");
    return Task.CompletedTask;
});

// Routing must see the path without its base, so it comes after.
app.UseRouting();

app.UseStatusCodePagesWithReExecute("/not-found", createScopeForStatusCodePages: true);
app.UseAntiforgery();

app.MapStaticAssets();

// The static form of the file drop zone page posts here, under the base of its mode. The answer names the field, the
// file name and the length of each file that came. Nothing is kept: a body of this size is held in memory, never on
// disk, and a larger one is refused before it is read. ASP.NET Core holds up to 64 KB of a posted file in memory.
app.MapPost("/upload-check", (IFormFileCollection files) =>
{
    var page = new StringBuilder("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\"><title>Upload check</title></head><body><h1>Upload check</h1>");
    page.Append(CultureInfo.InvariantCulture, $"<p id=\"upload-count\">Files received: {files.Count}. Nothing was stored.</p><ul id=\"upload-files\">");
    foreach (IFormFile file in files)
    {
        page.Append(CultureInfo.InvariantCulture,
            $"<li data-field=\"{HtmlEncoder.Default.Encode(file.Name)}\" data-name=\"{HtmlEncoder.Default.Encode(file.FileName)}\" data-length=\"{file.Length}\">");
        page.Append(CultureInfo.InvariantCulture, $"{HtmlEncoder.Default.Encode(file.Name)}: {HtmlEncoder.Default.Encode(file.FileName)}, {file.Length} bytes</li>");
    }
    page.Append("</ul><p><a href=\"file-drop-zone#form\">Back to the file drop zone</a></p></body></html>");
    return Results.Content(page.ToString(), "text/html; charset=utf-8");
}).WithMetadata(new RequestSizeLimitAttribute(48 * 1024));

// A page reads a posted form before it binds it, so the size of a post is limited first. The largest form is the static Site
// settings page, with a logo of up to 1 MiB that the page checks itself; 64 KiB more is room for its fields and the multipart
// framing. A larger post is refused before it is read to the end.
const long PagePostLimit = 1024 * 1024 + 64 * 1024;

app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(Routes).Assembly)
    .WithMetadata(new RequestSizeLimitAttribute(PagePostLimit), new RequestFormLimitsAttribute { MultipartBodyLengthLimit = PagePostLimit });

app.Run();

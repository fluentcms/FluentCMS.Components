using FluentCMS.Components.Browser.Harness;
using Microsoft.Playwright;
using static Microsoft.Playwright.Assertions;

namespace FluentCMS.Components.Browser.Forms;

internal static class TimeBindingComparison
{
    internal static async Task<string> CompareAsync(GalleryFixture gallery, RenderMode mode)
    {
        var cases = new List<Witness>();
        foreach (string field in new[] { "framework", "component", "wrapped" })
        {
            cases.Add(await RunAsync(gallery, mode, field, refresh: true));
        }
        if (cases.All(result => result.NativeBlocked))
        {
            cases.Add(await RunAsync(gallery, mode, "framework", refresh: false));
        }
        return string.Join('\n', cases.Select(result => result.Description));
    }

    private static async Task<Witness> RunAsync(GalleryFixture gallery, RenderMode mode, string field, bool refresh)
    {
        string prefix = $"Time comparison {field}, explicit field-change refresh={refresh}";
        try
        {
            await using GalleryPage sample = await gallery.OpenAsync(mode, $"temporal-binding-probe?field={field}&refresh={(refresh ? "true" : "false")}");
            IPage page = sample.Page;
            page.SetDefaultTimeout(5000);
            ILocator input = page.Locator("#integration-quiet");
            await Expect(input).ToHaveAttributeAsync("type", "time");
            await Expect(input).ToHaveAttributeAsync("step", "1");
            await Expect(input).ToHaveAttributeAsync("name", "Model.QuietTime");
            await Expect(input).ToHaveValueAsync("09:15:30");
            await Expect(page.Locator("#integration-change-count")).ToHaveTextAsync("0");

            await QuietTimeEvidence.StartAsync(page, traceWrites: true);
            await TemporalInput.ClearOptionalAsync(page, "integration-quiet");
            await Expect(page.Locator("#integration-change-count")).ToHaveTextAsync("1");
            await Expect(page.Locator("#integration-last-change")).ToHaveTextAsync("QuietTime");
            await Expect(page.Locator("#integration-model-quiet")).ToHaveTextAsync("(empty)");
            ILocator save = page.Locator("#integration-save");
            Assert.True(await save.EvaluateAsync<bool>("el => !el.form.noValidate && !el.formNoValidate"));
            bool invalid = await input.EvaluateAsync<bool>("el => el.matches(':invalid')");
            string before = await QuietTimeEvidence.ReadAsync(page, compact: true);

            // Observation only: normal Save with constraints still active, even in a blocked witness.
            await save.ClickAsync();
            bool submitted = await page.EvaluateAsync<bool>("window.integrationQuietTrace.steps.some(step => step.at === 'submit')");
            ILocator outcome = page.Locator("#probe-outcome");
            ILocator receiver = page.Locator("#probe-received");
            string? mismatch = null;
            try
            {
                Assert.Equal(!invalid, submitted);
                if (submitted)
                {
                    await Expect(outcome).ToHaveTextAsync("Saved");
                    await Expect(receiver).ToHaveTextAsync("(empty)");
                }
                else
                {
                    await Expect(input).ToBeFocusedAsync();
                    await Expect(outcome).ToHaveTextAsync("(not submitted)");
                }
            }
            catch (Exception error) when (error is Xunit.Sdk.XunitException or PlaywrightException)
            {
                mismatch = error.Message;
            }
            string label = $"{prefix}: :invalid before Save={invalid}; submit={submitted}; host={await outcome.TextContentAsync()}; receiver={await receiver.TextContentAsync()}";
            string[] saveEvents = await page.EvaluateAsync<string[]>("""
                window.integrationQuietTrace.steps.filter(step => step.at === 'submit' || step.at === 'invalid').map(step => `${step.at}: ${step.details.target}; active=${step.active}`)
                """);
            return new Witness(invalid && !submitted && mismatch is null,
                $"{label}\nBefore Save witness: {before}\nSave events: {string.Join(", ", saveEvents)}" + (mismatch is null ? "" : $"\nWitness mismatch: {mismatch}"));
        }
        catch (Exception error)
        {
            return new Witness(false, $"{prefix}: witness failed ({error.GetType().Name}): {error.Message}");
        }
    }

    private sealed record Witness(bool NativeBlocked, string Description);
}

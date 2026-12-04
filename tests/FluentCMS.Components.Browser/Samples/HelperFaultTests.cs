using FluentCMS.Components.Browser.Harness;
using Xunit.Sdk;

namespace FluentCMS.Components.Browser.Samples;

// Each helper must fail on a fault. The pages here are set by the test itself, so the gallery
// holds no fault. These run once for a browser, in no render mode.
public sealed class HelperFaultTests(GalleryFixture gallery)
{
    private const string Head = "<!doctype html><html lang='en'><head><meta charset='utf-8'><meta name='viewport' content='width=device-width'><title>Fault</title></head>";

    [Fact]
    public async Task AxeFailsOnAButtonWithoutAName()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<body><main><h1>Fault</h1><button></button></main></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Accessibility.AssertNoViolationsAsync(page.Page));

        Assert.Contains("button-name", failure.Message);
        Assert.Contains("button", failure.Message);
        Assert.Contains("https://dequeuniversity.com/rules/axe/", failure.Message);
    }

    // The same faults put into a real page of the gallery, in the three modes, by script.
    [Theory]
    [ModeData]
    public async Task HelpersSeeAFaultInjectedIntoAGalleryPage(RenderMode mode)
    {
        await using GalleryPage page = await gallery.OpenAsync(mode, "tokens");
        await page.Page.EvaluateAsync("""
            () => document.querySelector('main').insertAdjacentHTML('beforeend',
              '<button id="fault-a" style="width:20px;height:20px;padding:0"></button><button id="fault-b" style="width:20px;height:20px;padding:0"></button>')
            """);

        XunitException axe = await Assert.ThrowsAnyAsync<XunitException>(() => Accessibility.AssertNoViolationsAsync(page.Page));
        XunitException size = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button-name", axe.Message);
        Assert.Contains("fault-a", size.Message);
    }

    [Fact]
    public async Task AxePassesACleanPage()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<body><main><h1>Clean</h1><button>Save</button></main></body></html>");

        await Accessibility.AssertNoViolationsAsync(page.Page);
    }

    [Fact]
    public async Task TargetSizeFailsOnTwoTargetsOf20Pixels()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<body><button id='a' style='width:20px;height:20px;padding:0'>A</button><button id='b' style='width:20px;height:20px;padding:0'>B</button></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#a", failure.Message);
        Assert.Contains("20.0 by 20.0 px", failure.Message);
    }

    [Fact]
    public async Task TargetSizeCountsAPseudoElementThatWidensTheTargetAndRejectsOneThatFallsShort()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>button {position:relative;width:20px;height:20px;margin:40px;padding:0;border:0} button::before {position:absolute;content:""}
            #wide::before {inset:-2px} #short::before {inset:-1.5px}</style>
            <div style="height:2000px"></div><button id="wide">A</button><button id="short">B</button></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#short", failure.Message);
        Assert.DoesNotContain("button#wide", failure.Message);
        Assert.Equal(0, await page.Page.EvaluateAsync<int>("scrollY"));
    }

    [Fact]
    public async Task TargetSizeRejectsAnIsolatedSmallTargetAndAnInlineLink()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<body><button id='alone' style='width:20px;height:20px;padding:0;margin:40px'>A</button><p>Read the <a id='guide' href='#x'>guide</a> first.</p></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#alone", failure.Message);
        Assert.Contains("a#guide", failure.Message);
    }

    [Fact]
    public async Task TargetSizeRejectsTouchingThinButtons()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body style="display:flex"><button id="short" style="width:10px;height:10px;padding:0">A</button>
            <button id="long" style="width:100px;height:10px;padding:0">B</button></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#short", failure.Message);
        Assert.Contains("button#long", failure.Message);
    }

    [Fact]
    public async Task TargetSizeDoesNotCountTheGapBetweenCheckboxesAndTheirLabels()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>main {display:flex} input {width:12px;height:12px;margin:0} label {display:block;width:40px;height:12px}</style>
            <main><input id="a" type="checkbox"><input id="b" type="checkbox"></main>
            <div style="margin:60px"><label for="a">One</label><label for="b">Two</label></div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("input#a", failure.Message);
        Assert.Contains("input#b", failure.Message);
    }

    [Fact]
    public async Task TargetSizeChecksTreeItemsOutsideTheTabOrder()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><div role="tree"><div role="treeitem" tabindex="0" style="height:24px">First</div>
            <div id="second" role="treeitem" tabindex="-1" onclick="this.focus()" style="height:12px">Second</div></div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("div#second", failure.Message);
    }

    // A box of 24 pixels that an ancestor clips to 12 can be hit only across those 12.
    [Fact]
    public async Task TargetSizeMeasuresWhatAClippingAncestorLeaves()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><div style="height:12px;overflow:hidden"><button id="cut" style="width:24px;height:24px;padding:0">A</button></div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#cut \"A\": 24.0 by 12.0 px", failure.Message);
    }

    // The box of an open tree item holds its children; its own target is its row.
    [Fact]
    public async Task TargetSizeMeasuresTheRowOfAnOpenTreeItem()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><ul role="tree"><li id="open" role="treeitem" aria-expanded="true" tabindex="0"><div style="height:12px">Parent</div>
            <ul role="group"><li role="treeitem" tabindex="-1" style="height:24px">Child</li><li role="treeitem" tabindex="-1" style="height:24px">Child</li></ul></li></ul></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("li#open", failure.Message);
    }

    // A hit on an item of a nested group is not a hit on the open item above it.
    [Fact]
    public async Task TargetSizeDoesNotCountTheItemsOfANestedGroup()
    {
        string grandchildren = string.Concat(Enumerable.Repeat("""<li role="treeitem" tabindex="-1" style="height:24px">Grandchild</li>""", 10));
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><ul role="tree" style="margin:40px"><li id="root" role="treeitem" aria-expanded="true" tabindex="0"><div style="height:12px">Root</div>
            <ul role="group"><li role="treeitem" aria-expanded="true" tabindex="-1"><div style="height:12px">Child</div><ul role="group">
            """ + grandchildren + "</ul></li></ul></li></ul></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("li#root", failure.Message);
    }

    // A box that hides its overflow cannot be scrolled by a person, so what it hides stays hidden for the measure.
    [Fact]
    public async Task TargetSizeDoesNotScrollABoxThatHidesItsOverflow()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><div style="height:30px;overflow:hidden"><div style="height:18px"></div><button id="half" style="width:24px;height:24px;padding:0">A</button></div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#half", failure.Message);
    }

    // A radio that is hidden for its label is measured by its label, which here is too short.
    [Fact]
    public async Task TargetSizeMeasuresTheLabelOfAHiddenRadio()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><input id="choice" type="radio" name="a" style="position:absolute;opacity:0;pointer-events:none">
            <label for="choice" style="display:inline-block;width:80px;height:16px;margin:40px">Choice</label></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("input#choice", failure.Message);
    }

    // A control with no box of its own is measured by what a pointer hits, here a pseudo-element of 10 pixels.
    [Fact]
    public async Task TargetSizeProbesAControlWithAnEmptyBox()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>#empty {position:relative;width:0;height:0;padding:0;border:0;margin:40px}
            #empty::before {content:"";position:absolute;inset:-5px}</style><button id="empty" aria-label="Empty"></button></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("button#empty", failure.Message);
    }

    [Fact]
    public async Task TargetSizeChecksMenuItemsThatAreNotButtons()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><div role="menu"><div id="check" role="menuitemcheckbox" aria-checked="false" tabindex="-1" style="height:12px">Bold</div></div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertTargetSizesAsync(page.Page));

        Assert.Contains("div#check", failure.Message);
    }

    [Fact]
    public async Task TargetSizeExcludesControlsDisabledByAFieldset()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><fieldset disabled style="display:flex"><button style="width:10px;height:10px;padding:0">A</button>
            <button style="width:10px;height:10px;padding:0">B</button></fieldset></body></html>
            """);

        await Wcag.AssertTargetSizesAsync(page.Page);
    }

    [Fact]
    public async Task TargetSizeAcceptsAnActual24PixelTargetOrAssociatedLabel()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><button style="width:24px;height:24px;padding:0">A</button><input id="opt" type="checkbox">
            <label for="opt" style="display:inline-block;width:24px;height:24px">B</label></body></html>
            """);

        await Wcag.AssertTargetSizesAsync(page.Page);
    }

    [Fact]
    public async Task ReflowFailsOnAPageThatScrollsSidewaysAt320()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<body><div id='wide' style='width:600px'>Wide</div></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoHorizontalScrollAsync(page.Page));

        Assert.Contains("div#wide", failure.Message);
    }

    [Fact]
    public async Task ReflowPassesAWideTableThatScrollsInsideItsOwnBox()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<body><div style='overflow-x:auto'><table style='width:600px'><tr><td>Wide</td></tr></table></div></body></html>");

        await Wcag.AssertNoHorizontalScrollAsync(page.Page);
    }

    [Fact]
    public async Task MotionFailsOnAnAnimationThatIgnoresReducedMotion()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<style>@keyframes slide {{ from {{ margin-left: 0 }} to {{ margin-left: 200px }} }} #mover {{ animation: slide 2s infinite alternate }}</style><body><div id='mover'>Moves</div></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoMotionAsync(page.Page));

        Assert.Contains("div#mover", failure.Message);
    }

    // Movement that no box of an element shows: a pseudo-element, a background that travels, and a spinner that jumps
    // in steps with still frames between them.
    [Theory]
    [InlineData("@keyframes slide { to { translate: 120px } } #mover::after { content: ''; display: block; width: 10px; height: 10px; animation: slide 2s infinite alternate }", "::after animates translate")]
    [InlineData("@keyframes travel { to { background-position: 200px 0 } } #mover { height: 10px; background: linear-gradient(90deg, red, blue); animation: travel 2s linear infinite }", "div#mover")]
    [InlineData("@keyframes spin { to { rotate: 1turn } } #mover { width: 20px; animation: spin 2s steps(4) infinite }", "div#mover")]
    public async Task MotionFailsOnMovementThatNoBoxShows(string css, string expected)
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<style>{css}</style><body><div id='mover'>Moves</div></body></html>");

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoMotionAsync(page.Page));

        Assert.Contains(expected, failure.Message);
    }

    // A transition that starts after the window that watches the interaction still counts.
    [Fact]
    public async Task MotionFailsOnATransitionThatWaitsForItsDelay()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>#marker {width:20px;transition:transform 300ms linear 600ms} button:hover + #marker {transform:translateX(120px)}</style>
            <button>Hover me</button><div id="marker">→</div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoMotionAsync(page.Page, () => page.Page.Locator("button").HoverAsync()));

        Assert.Contains("div#marker", failure.Message);
    }

    [Fact]
    public async Task MotionPassesAnAnimationThatReducedMotionTurnsOff()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<style>@keyframes slide {{ from {{ margin-left: 0 }} to {{ margin-left: 200px }} }} @media (prefers-reduced-motion: no-preference) {{ #mover {{ animation: slide 2s infinite alternate }} }}</style><body><div id='mover'>Still</div></body></html>");

        await Wcag.AssertNoMotionAsync(page.Page);
    }

    [Fact]
    public async Task MotionFailsDuringATwoSecondHoverTransition()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>#marker {width:20px;transition:transform 2s linear} button:hover + #marker {transform:translateX(120px)}</style>
            <button>Hover me</button><div id="marker" ontransitionend="this.dataset.done='true'">→</div></body></html>
            """);

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoMotionAsync(page.Page, async () =>
        {
            await page.Page.Locator("button").HoverAsync();
            await page.Page.Locator("#marker[data-done=true]").WaitForAsync();
        }));

        Assert.Contains("div#marker", failure.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task MotionDistinguishesADrawerSlideFromAnInstantOpen(bool slide)
    {
        string transition = slide ? "transition:transform 400ms linear" : "";
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + $$"""
            <body><style>aside {width:150px;transform:translateX(-180px);{{transition}}
            } aside.open {transform:none}</style>
            <button onclick="document.querySelector('aside').classList.add('open')">Open</button>
            <aside id="drawer" ontransitionend="this.dataset.done='true'">Drawer</aside></body></html>
            """);

        async Task OpenDrawerAsync()
        {
            await page.Page.Locator("button").ClickAsync();
            await page.Page.Locator(slide ? "#drawer.open[data-done=true]" : "#drawer.open").WaitForAsync();
            Assert.Equal("none", await page.Page.Locator("#drawer").EvaluateAsync<string>("el => getComputedStyle(el).transform"));
        }

        if (slide)
        {
            XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => Wcag.AssertNoMotionAsync(page.Page, OpenDrawerAsync));
            Assert.Contains("aside#drawer", failure.Message);
        }
        else
        {
            await Wcag.AssertNoMotionAsync(page.Page, OpenDrawerAsync);
        }
    }

    [Fact]
    public async Task MotionPassesAStationaryColorAnimation()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(Head + """
            <body><style>@keyframes tint {from {color:red} to {color:blue}} #still {animation:tint 2s infinite alternate}</style>
            <div id="still">Still</div></body></html>
            """);

        Assert.True(await page.Page.Locator("#still").EvaluateAsync<bool>("el => el.getAnimations().some(a => a.playState === 'running')"));
        await Wcag.AssertNoMotionAsync(page.Page);
    }

    [Fact]
    public async Task KeyboardFailsAndNamesTheStopsWhenTabCannotReachAnElement()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync(
            $"{Head}<body><button>First</button><button>Second</button><div id='target' onclick='void 0'>A mouse-only control</div></body></html>");
        KeyboardDriver keys = page.Page.Keys();

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => keys.TabToAsync("#target", maxPresses: 5));

        Assert.Contains("did not reach '#target'", failure.Message);
        Assert.Contains("\"First\"", failure.Message);
        Assert.Contains("\"Second\"", failure.Message);
    }

    [Fact]
    public async Task KeyboardFailsWhenFocusIsNotWhereAPatternSaysItIs()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<body><button>First</button><button id='second'>Second</button></body></html>");
        KeyboardDriver keys = page.Page.Keys();

        await keys.TabAsync();

        XunitException failure = await Assert.ThrowsAnyAsync<XunitException>(() => keys.AssertFocusAsync("#second"));
        Assert.Contains("is on <button> \"First\"", failure.Message);
        await keys.TabAsync();
        await keys.AssertFocusAsync("#second");
    }

    // Playwright's Firefox has left an element that lost focus still matching :focus (#197). Every read follows
    // document.activeElement; here :focus matches a button in a frame, and the document gives the frame as its active element,
    // which :focus does not match. Not a faked activeElement: the name is read in Playwright's isolated world, which would not see it.
    [Fact]
    public async Task KeyboardReadsFocusFromTheActiveElementWhereFocusMatchesAnother()
    {
        await using GalleryPage page = await gallery.OpenBlankAsync($"{Head}<body><iframe id='second' title='Second' srcdoc='<button>First</button>'></iframe></body></html>");
        KeyboardDriver keys = page.Page.Keys();
        await keys.TabAsync();
        Assert.Equal("First", await page.Page.Locator("#second").ContentFrame.Locator("button:focus").InnerTextAsync());

        await keys.AssertFocusNameAsync("Second");
        Assert.Equal("second", (await keys.FocusAsync()).Id);
        await keys.AssertFocusAsync("#second");
    }
}

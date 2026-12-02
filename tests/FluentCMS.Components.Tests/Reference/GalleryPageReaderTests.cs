namespace FluentCMS.Components.Tests.Reference;

public sealed class GalleryPageReaderTests
{
    private static GalleryPageModel Read(string razor) =>
        GalleryPageReader.Read(razor, route => route == "button" ? "button.md" : null);

    [Fact]
    public void KeepsTheProseOfASectionAndSkipsTheDemoAndItsOutput()
    {
        GalleryPageModel page = Read(""""
            @page "/sample"
            <GalleryPage Title="Sample" Level="ComponentLevel.Native">
                <Lede>Does <code>this</code> and <PageLink Page="button">that</PageLink>.</Lede>
                @if (Done)
                {
                    <p>A note of the page.</p>
                }
                <Section Title="Use it">
                    <p>Use it like this.</p>
                    <Demo>
                        <p>Output of the demo.</p>
                    </Demo>
                    <p id="out">Status</p>
                    <Example Code="@UseCode" />
                </Section>
            </GalleryPage>
            @code {
                private const string UseCode = """
                    <FlButton>Save</FlButton>
                    """;
            }
            """");

        Assert.Equal("Sample", page.Title);
        Assert.Equal("Native", page.Level);
        Assert.Equal("Does `this` and [that](button.md).", page.Lede);
        PageSection section = Assert.Single(page.Sections);
        Assert.Equal(["Use it like this."], section.Blocks.OfType<ProseBlock>().Select(block => block.Text));
        Assert.Equal("<FlButton>Save</FlButton>", Assert.Single(section.Blocks.OfType<ExampleBlock>()).Code);
    }

    [Fact]
    public void ReadsParametersWithTheMarkupOfTheirType()
    {
        GalleryPageModel page = Read("""
            <GalleryPage Title="Sample">
                <Section Title="Parameters">
                    <ParameterTable>
                        <ParameterRow Name="Items" Type="IReadOnlyList<FlFile>" Default="[]">Use <code>@@bind-Items</code> with a <code>List&lt;string&gt;</code>.</ParameterRow>
                        <ParameterRow Name="Label" Type="string?">The name.</ParameterRow>
                    </ParameterTable>
                </Section>
            </GalleryPage>
            """);

        ParameterBlock table = page.Sections[0].Blocks.OfType<ParameterBlock>().Single();
        Assert.Equal(new ParameterRow("Items", "IReadOnlyList<FlFile>", "[]", "Use `@bind-Items` with a `List<string>`."), table.Rows[0]);
        Assert.Null(table.Rows[1].Default);
    }

    [Fact]
    public void ReadsTheItemsOfASpecRow()
    {
        GalleryPageModel page = Read("""
            <GalleryPage Title="Sample">
                <Section Title="Spec">
                    <SpecTable>
                        <SpecRow Name="Keys">Arrow keys.<ul><li>Down moves on.</li><li>Up moves back.</li></ul></SpecRow>
                    </SpecTable>
                </Section>
            </GalleryPage>
            """);

        SpecRow row = page.Sections[0].Blocks.OfType<SpecBlock>().Single().Rows.Single();
        Assert.Equal("Arrow keys.", row.Text);
        Assert.Equal(["Down moves on.", "Up moves back."], row.Items);
    }

    [Fact]
    public void RefusesRazorCodeInTheDescriptionOfAParameterAndSkipsItInAParagraph()
    {
        InvalidOperationException error = Assert.Throws<InvalidOperationException>(() => Read("""
            <GalleryPage Title="Sample">
                <Section Title="Parameters">
                    <ParameterTable>
                        <ParameterRow Name="Count" Type="int">Counts @_count.</ParameterRow>
                    </ParameterTable>
                </Section>
            </GalleryPage>
            """));
        Assert.Contains("@_count", error.Message, StringComparison.Ordinal);

        GalleryPageModel page = Read("""
            <GalleryPage Title="Sample">
                <Section Title="Use it">
                    <p>Count: @_count</p>
                    <p>Kept.</p>
                </Section>
            </GalleryPage>
            """);
        Assert.Equal(["Kept."], page.Sections[0].Blocks.OfType<ProseBlock>().Select(block => block.Text));
    }

    [Fact]
    public void TakesTheIndentationOfTheClosingQuotesOffAnExample()
    {
        const string razor = "    private const string Code = \"\"\"\n        <div>\n            <b>x</b>\n        </div>\n        \"\"\";\n";

        Assert.Equal("<div>\n    <b>x</b>\n</div>", GalleryPageReader.ResolveConstant(razor, "Code"));
    }

    [Fact]
    public void LevelMeaningsComeFromTheGalleryPage()
    {
        string root = ComponentReference.FindRoot();
        string razor = File.ReadAllText(Path.Combine(root, "gallery", "Gallery.Client", "Chrome", "GalleryPage.razor"));

        IReadOnlyDictionary<string, string> meanings = GalleryPageReader.LevelMeanings(razor);

        Assert.StartsWith("Markup and CSS", meanings["Static"], StringComparison.Ordinal);
        Assert.StartsWith("Its behaviour comes from native elements", meanings["Native"], StringComparison.Ordinal);
        Assert.StartsWith("It needs an interactive render mode", meanings["Interactive"], StringComparison.Ordinal);
    }

    [Fact]
    public void ReadsTheMessagesOfTheExceptionsASourceThrows()
    {
        const string source = """
            if (Max <= 0) { throw new InvalidOperationException("Max must be a number greater than 0."); }
            throw new InvalidOperationException(Submit
                ? "Choose one, not both."
                : $"Value must be from 0 to Max ({Max}).");
            throw new ArgumentException("A toast needs a Title.", nameof(message));
            """;

        Assert.Equal(
            [
                ("InvalidOperationException", "Max must be a number greater than 0."),
                ("InvalidOperationException", "Choose one, not both."),
                ("InvalidOperationException", "Value must be from 0 to Max (…)."),
                ("ArgumentException", "A toast needs a Title."),
            ],
            ComponentReference.ThrowsIn(source));
    }
}

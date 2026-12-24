# Problem summary

Says that a form was refused and lists its problems, each a link to the control of its field. It takes focus when the form is refused, and a link takes focus to its control, opening the tab it is on.

- **Components:** `FlProblemSummary`
- **Level:** Static. Markup and CSS. It works fully with no code running.

## Level and the static fallback

- **Level.** The links work with no script, and the static summary takes focus by itself.

## Examples

### A refused form

Press Invite with the form as it is. The summary lists three problems: one of the whole form, which belongs to no field and has no link; the name, on this tab; and the role, on the Access tab. Focus moves to the summary. Follow a link: the tab of its field opens and focus moves to the control, whose message is its description. In a static page the same form posts, the page that comes back takes focus to the summary, and with no script the links are plain links to the ids of the controls.

```razor
<FlProblemSummary Title="The person was not invited. Correct the problems and try again." Problems="problems" />
<form method="post" @formname="invite" @onsubmit="Invite">
    <AntiforgeryToken />
    <FlTabs Label="Invitation">
        <FlTab Value="person" Text="Person">
            <FlField Label="Name" Required Error="@Message("invite-name")"><FlTextInput id="invite-name" name="Name" @bind-Value="Name" /></FlField>
            <FlField Label="Email address"><FlTextInput name="Email" @bind-Value="Email" /></FlField>
        </FlTab>
        <FlTab Value="access" Text="Access">
            <FlField Label="Role" Required Error="@Message("invite-role")"><FlSelect id="invite-role" name="Role" @bind-Value="Role" Options="Roles" /></FlField>
        </FlTab>
    </FlTabs>
    <FlButton Type="FlButtonType.Submit" formnovalidate>Invite</FlButton>
</form>

@code {
    [SupplyParameterFromForm(FormName = "invite")] private string? Name { get; set; }
    [SupplyParameterFromForm(FormName = "invite")] private string? Email { get; set; }
    [SupplyParameterFromForm(FormName = "invite")] private string? Role { get; set; }
    private static readonly FlSelectOption[] Roles = [new("author", "Author"), new("guest", "Guest")];
    private IReadOnlyList<FlProblem> problems = [];

    private void Invite() => problems =
    [
        .. !string.IsNullOrWhiteSpace(Email) || Role == "guest" ? [] : new[] { new FlProblem("Give an email address, or choose the Guest role.") },
        .. !string.IsNullOrWhiteSpace(Name) ? [] : new[] { new FlProblem("Enter a name.") { For = "invite-name" } },
        .. !string.IsNullOrWhiteSpace(Role) ? [] : new[] { new FlProblem("Choose a role.") { For = "invite-role" } },
    ];
    private string? Message(string id) => problems.FirstOrDefault(problem => problem.For == id)?.Text;
}
```

### Focus and what is heard

The summary is no live region, so the refusal is heard once: when focus moves to it, its title names it and its list describes it. Raise no toast and announce nothing else for the same refusal. On a static page the summary has `autofocus`, since the page that shows it is the answer to the post that was refused. On an interactive page the host calls `FocusAsync` after the render that shows it, after each refused submit; the summary never takes focus by itself there.

A link opens the tab panel or the disclosure of the library that holds its control, as a press would, so a host that binds the tab hears the change. A part of the host's own, such as a block it collapses or a dialog, is the host's to open: open the parts that hold a problem when the summary is shown.

```razor
<FlProblemSummary @ref="summary" Title="The entry was not published. Correct the problems and try again." Problems="problems" />
<form method="post" @formname="publish" @onsubmit="Publish">
    <AntiforgeryToken />
    <FlField Label="Title" Required Error="@problems.FirstOrDefault()?.Text"><FlTextInput id="entry-title" name="Title" @bind-Value="Title" /></FlField>
    <FlButton Type="FlButtonType.Submit" formnovalidate>Publish</FlButton>
</form>

@code {
    [SupplyParameterFromForm(FormName = "publish")] private string? Title { get; set; }
    private FlProblemSummary? summary;
    private IReadOnlyList<FlProblem> problems = [];
    private bool focusSummary;

    private void Publish()
    {
        problems = string.IsNullOrWhiteSpace(Title) ? [new("Enter a title.") { For = "entry-title" }] : [];
        focusSummary = problems.Count > 0;
    }

    // On a static page the summary takes focus by itself; this runs only in an interactive mode.
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (focusSummary && summary is not null)
        {
            focusSummary = false;
            await summary.FocusAsync();
        }
    }
}
```

## Parameters

| Parameter | Type | Default | What it does |
| --- | --- | --- | --- |
| `Title` | `string` | `Required` | What was refused, and what to do: "The entry was not published. Correct the problems and try again." It names the summary. |
| `Problems` | `IReadOnlyList<FlProblem>` | `Required` | The problems, in the order of the form; put those of no field first. With none, nothing is rendered. Each has a `Text` and, for the problem of a field, `For`, the id of its control. |
| `AdditionalAttributes` | `IReadOnlyDictionary<string, object>?` | `null` | Go on the summary; your classes are added. An `id` is the summary's, and its parts are named after it. The role, the name, the description, `tabindex` and `autofocus` stay the component's. |

## Keyboard and ARIA

- **Keys.** Each link is a Tab stop and follows with Enter. The library's script opens the tab panels and the closed `details` that hold the control, focuses it and scrolls its field into view; where it cannot focus it, the link is followed as usual. With no script, every panel of a set of tabs is in the page, and the browser follows the link to the control.

## Spec

- **Element.** A `div` with `role="group"` and `tabindex="-1"`, named by its title through `aria-labelledby` and described by its list through `aria-describedby`. The title is a `p`, the problems a `ul`. The problem of a field is a link to the path and query of the page with the id of its control as the fragment, not a bare fragment, which resolves against `<base href>`; a problem of no field is text.
- **Text.** Give the message the field shows. A message that leans on its label next to the field, such as "A value is required.", says which field in the summary: "Title: a value is required." The words and their punctuation are the host's.
- **Focus.** `autofocus` where the page is not interactive. `FocusAsync` answers false and asks nothing where the page is static, before the summary has rendered and when it has no problems. Following a link focuses the control, whose field describes it with its message first.
- **Classes.** The danger alert, `fl-alert fl-alert--danger` with `fl-alert__content` and `__title`; `fl-problem-summary`, `__list` and `__link`, with `fl-link`.
- **Tokens.** Those of the danger alert and the link, the focus ring.

## Throws

The component, or its service, throws for each of these, and the message says what to change. The type is `InvalidOperationException` unless it is named.

- FlProblemSummary needs a nonblank Title that says what was refused.
- Every FlProblem needs a nonblank Text.

## See also

- [All components](README.md)
- [Render modes](../guides/render-modes.md), for what runs where no code does
- [Forms](../guides/forms.md)

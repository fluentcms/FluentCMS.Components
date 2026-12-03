# 0016. The summary of a form's problems

Status: accepted, 3 December 2026.

## Context

A form that is refused as a whole needs one place that says so and names each problem, with a link to the field it belongs to (issue 229). The library had the message of a field and the alert, and nothing that joins them. The admin of FluentCMS needs it on every form: users, roles, API keys, webhooks, settings, and the entry editor, where a field may sit on another tab or inside a block. Its mockups (`entry-fields.html#invalid`, `entry-unsaved.html#refused`) draw a danger alert with a title and a list of links.

The issue left open: a component, a parameter of the form's validation or a recipe; whether a closed part is the host's to open; where focus goes; how it is heard; and which text it shows.

### What was seen

On 3 December 2026, in the gallery's `problem-summary` page, with the browser tests of this change in Chromium (Playwright's build), in the three render modes and with scripting turned off.

- **Blazor does not move focus along a link.** In an interactive mode the router takes a click on a link to the same page with a fragment, and in a static page so does `blazor.web.js` for enhanced navigation. Both scroll to the element and leave focus on the link. With the script's handler removed, following a link left the tab of the control closed and focus on the link, in all three modes. The app shell's skip link met the same and moves focus in the script.
- **A bare fragment is another page.** `href="#id"` resolves against `<base href>`, which in the gallery, and in a Blazor host under a path, is not the page.
- **With no script the browser does it.** A link to the path of the page with the control's id as its fragment moves focus to the control, and with no script every panel of `FlTabs` is in the page. Chromium also opens a closed `details` that holds the target.
- **The field already says what is wrong.** `FlField` puts its message first in the control's `aria-describedby`, so focus on the control reads the message.

## Decision

**A component, `FlProblemSummary`**, with a `Title` and a list of `FlProblem`, each a `Text` and, for a field, `For`: the id of its control. A recipe would leave every host to find the four traps above; a parameter of validation has nowhere to live, since the form is the framework's `EditForm` and the problems of a refusal come from the `EditContext`, the host's rules and the server alike. With no problems it renders nothing.

**Markup.** The danger alert's classes on a `div` with `role="group"` and `tabindex="-1"`, named by its title and described by its list. The problem of a field is a link to the path and query of the page with the control's id as the fragment, with `data-enhance-nav="false"`, so it is a plain link that works with no script. A problem that belongs to no field is text in the same list. The host gives the order: the problems of no field first, since they concern the whole form, then those of the fields in the order of the form.

**Focus after a refused submit: the summary.** A static page is the answer to the post that was refused, so a summary rendered where the page is not interactive has `autofocus` and takes focus as the page loads, with no script. In an interactive mode the host calls `FocusAsync` after the render that shows it, after each refused submit; the summary never takes focus by itself there, as no input does (`FocusAsync` of the inputs).

**Focus after a link: the control.** The library's script takes the click before Blazor, opens what holds the control, focuses it and scrolls its field into view, so that its label is seen: the browser alone puts the control at the top of the view, above its label. The field describes the control with its message first. Where the script cannot focus the control, the link is followed as usual.

**Closed parts.** The library opens its own: a tab panel of `FlTabs`, by pressing its tab, so that .NET hears the change and a host that binds the tab may refuse it; and a closed `details`, which an `FlDisclosure` is. Anything else is the host's: a part of its own that does not render its fields while closed, or a dialog. It opens the parts that hold a problem when it shows the summary. There is no callback when a link is followed.

**Heard once.** The summary is no live region. It is shown in the page and heard when focus moves to it, as record 0012 asks of a result that is shown in the page. The host raises no toast and calls no `Announce` for the same refusal.

**Text.** The summary repeats the message of the field, so that the person who follows a link hears the same words at the control. A message that leans on its label next to the field ("A value is required to publish.") says which field in the summary ("Title: a value is required to publish."), in the host's words and punctuation. The whole text is the link: a larger target, and a list of links read alone names each problem. The library adds no text of its own.

Other ways were weighed:

- **A recipe on `FlAlert`.** `FlAlert` owns its role and takes no focus; the host would write the address, the focus and the script.
- **A summary that reads the `EditContext`.** It would need the id of each field's control, which only the field knows, and `FlField` would have to register with it. The host already has both, and a refusal from the server is not in the `EditContext`.
- **A callback when a link is followed**, for the host to open its parts and move focus. It needs a second way from .NET to focus an element by id, and every host would write it for the tabs, which the script can press.
- **A live region.** It would speak with the focus that moves to it.

## Consequences

- The public API gains `FlProblemSummary` and `FlProblem`. The script gains one listener. No text of the library, no call from .NET to script and no dependency is added.
- The admin's mockups link the label alone and put the message after it. With this record the admin writes "Title: a value is required to publish." as one text, which is all the link.
- A host links a field only if it knows the id of its control: it gives the control an `id`, which `FlField` and the inputs keep.
- In a static page with script, the tabs are the script's, and the script opens them as a press would. In an interactive mode the host's bound tab follows the press.
- The script shows a pressed tab at once, so focus reaches the control before .NET answers. A host that refuses the tab hides the control again, and focus falls to the page: such a host moves focus itself.

**What would make a new record:** a host that must act at the moment a link is followed, such as a field that is not rendered until its part opens; a form that needs more than one summary; or a screen reader that does not read the group's description when focus moves to it.

## Not heard

No screen reader was run. These cases join the manual pass of issue 99, in NVDA with Chrome and Firefox and in VoiceOver with Safari:

1. After a refused post in a static page, the page loads with focus on the summary, and its title and its problems are read once.
2. After a refused submit in an interactive mode, focus moves to the summary and its title and its problems are read once, with no toast or announcement besides.
3. Following a link reads the control's label and its message.
4. Following a link to a control on another tab reads the control, not the tab.

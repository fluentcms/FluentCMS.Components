using System.Linq.Expressions;
using Bunit;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace FluentCMS.Components.Tests.Forms;

public sealed class FormPostBoundaryTests : IDisposable
{
    private readonly BunitContext _context = new();
    private int _seats = 6;
    private int _changes;

    [Fact]
    public async Task MalformedNumberIsAFrameworkParseErrorNotAHostRejectionOfAValidWireValue()
    {
        var editContext = new EditContext(this);
        Expression<Func<int>> expression = () => _seats;
        var field = FieldIdentifier.Create(expression);
        var cut = _context.Render<EditForm>(p => p.Add(f => f.EditContext, editContext)
            .Add(f => f.ChildContent, (RenderFragment<EditContext>)(_ => builder =>
            {
                builder.OpenComponent<FlField>(0);
                builder.AddComponentParameter(1, nameof(FlField.Label), "Seats");
                builder.AddComponentParameter(2, nameof(FlField.Help), "The draft can use up to 12 seats.");
                builder.AddComponentParameter(3, nameof(FlField.ChildContent), (RenderFragment)(child =>
                {
                    child.OpenComponent<FlNumberInput<int>>(0);
                    child.AddComponentParameter(1, nameof(FlNumberInput<int>.Value), _seats);
                    child.AddComponentParameter(2, nameof(FlNumberInput<int>.ValueExpression), expression);
                    child.AddComponentParameter(3, nameof(FlNumberInput<int>.ValueChanged), EventCallback.Factory.Create<int>(this, SetSeats));
                    child.AddComponentParameter(4, nameof(FlNumberInput<int>.DisplayName), "Seats");
                    child.CloseComponent();
                }));
                builder.CloseComponent();
            })));

        // A browser may sanitize this string before POST. Exercise the real component binder directly.
        await cut.Find("input[type=number]").ChangeAsync("not a number");
        Assert.Equal(0, _changes);
        Assert.Equal(6, _seats);
        Assert.Equal("The Seats field must be a number.", Assert.Single(editContext.GetValidationMessages(field)));
        var input = cut.Find("input[type=number]");
        Assert.Equal("true", input.GetAttribute("aria-invalid"));
        Assert.Equal($"{input.Id}__error {input.Id}__help", input.GetAttribute("aria-describedby"));

        await input.ChangeAsync("8");
        Assert.Equal(8, _seats);
        Assert.Equal(1, _changes);
        Assert.Empty(editContext.GetValidationMessages(field));
        Assert.Empty(cut.FindAll(".fl-field__error"));
    }

    private void SetSeats(int value)
    {
        _seats = value;
        _changes++;
    }

    public void Dispose() => _context.Dispose();
}

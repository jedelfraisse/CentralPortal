using Bunit;
using Microsoft.AspNetCore.Components;
using WebApp.Components.Shared;

namespace CentralPortal.Tests.Components;

// The shared pop-up (the User Directory's user details use it).
public class DialogTests : Bunit.TestContext
{
	private int _closed;

	private IRenderedComponent<Dialog> Render() => RenderComponent<Dialog>(p => p
		.Add(x => x.Title, (RenderFragment)(b => b.AddContent(0, "Jordan Rivera")))
		.Add(x => x.ChildContent, (RenderFragment)(b => b.AddMarkupContent(0, "<p id=\"inside\">Recent logins</p>")))
		.Add(x => x.OnClose, () => _closed++));

	public DialogTests() => JSInterop.Mode = JSRuntimeMode.Loose; // FocusAsync on first render

	[Fact]
	public void Shows_its_title_and_content_as_a_labelled_dialog()
	{
		var cut = Render();
		var dialog = cut.Find("[role=dialog]");
		Assert.Equal("true", dialog.GetAttribute("aria-modal"));
		Assert.Equal("Jordan Rivera", cut.Find($"#{dialog.GetAttribute("aria-labelledby")}").TextContent);
		Assert.Equal("Recent logins", cut.Find("#inside").TextContent);
	}

	[Fact]
	public void Closes_with_the_x_the_button_outside_clicks_and_escape_but_not_clicks_inside()
	{
		var cut = Render();

		// A click inside stops at the dialog box and reaches no close handler.
		Assert.Throws<MissingEventHandlerException>(() => cut.Find(".modal-content").Click());
		Assert.Equal(0, _closed);

		cut.Find(".btn-close").Click();
		cut.Find(".modal-footer button").Click();
		cut.Find("[role=dialog]").Click();
		cut.Find("[role=dialog]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
		cut.Find("[role=dialog]").KeyDown(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "a" });
		Assert.Equal(4, _closed);
	}
}

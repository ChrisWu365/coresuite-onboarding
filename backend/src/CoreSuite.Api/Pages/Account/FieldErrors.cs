using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace CoreSuite.Api.Pages.Account;

public static class FieldErrors
{
    /// <summary>Every error of one field (a refused password can have several reasons), each as an alert under the field.</summary>
    public static IHtmlContent FieldErrorList(this IHtmlHelper html, string field)
    {
        var content = new HtmlContentBuilder();
        foreach (var error in html.ViewData.ModelState[field]?.Errors ?? [])
        {
            var span = new TagBuilder("span");
            span.AddCssClass("error");
            span.Attributes["role"] = "alert";
            span.InnerHtml.Append(error.ErrorMessage);
            content.AppendHtml(span);
        }

        return content;
    }
}

namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>
/// What the shared delete confirmation (<c>_DeleteArticleDialog</c>) needs: the article's title for the question, its
/// slug for the form, and the <c>/{slug}/delete</c> address the confirmation posts to.
/// </summary>
/// <param name="Title">The article's current title, shown in the question.</param>
/// <param name="UrlSlug">The slug posted with the form; <see cref="DeleteModel"/> accepts it with or without a <c>file:</c> prefix.</param>
/// <param name="DeletePath">The root-relative <c>/{slug}/delete</c> address whose POST performs the soft delete.</param>
public sealed record class DeleteArticleDialogModel(string Title, string UrlSlug, string DeletePath);

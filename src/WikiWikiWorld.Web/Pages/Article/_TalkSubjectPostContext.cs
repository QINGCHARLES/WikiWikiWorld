namespace WikiWikiWorld.Web.Pages.Article;

/// <summary>Shares the thread and current nesting level with each recursive post partial.</summary>
/// <param name="Thread">Resolved topic, contributor lookup and canonical URLs.</param>
/// <param name="Node">The post whose body and replies are being rendered.</param>
/// <param name="Depth">Indentation level within the replies, starting at zero.</param>
public sealed record _TalkSubjectPostContext(TalkSubjectModel Thread, TalkSubjectModel.PostNode Node, int Depth);

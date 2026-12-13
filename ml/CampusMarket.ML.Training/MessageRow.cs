using Microsoft.ML.Data;

namespace CampusMarket.ML.Training;

// One row of ml/data/messages.csv: a chat message, whether it is spam, and its template.
public sealed class MessageRow
{
    [LoadColumn(0)]
    public string Text { get; set; } = string.Empty;

    [LoadColumn(1)]
    public bool IsSpam { get; set; }

    [LoadColumn(2)]
    public string TemplateId { get; set; } = string.Empty;
}

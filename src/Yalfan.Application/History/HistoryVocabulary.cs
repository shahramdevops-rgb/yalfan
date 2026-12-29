namespace Yalfan.Application.History;

/// <summary>Which part of an audit key names the part a row belongs to.</summary>
internal enum OwnerKey
{
    /// <summary>The whole key: the row is the part (a model, a size, a bag, a rate, a part of its making).</summary>
    Whole,

    /// <summary>The first part: a translation row belongs to the row it translates (<c>&lt;size id&gt;,fa</c>).</summary>
    First,

    /// <summary>The last part: a person's stage row is about the stage (<c>&lt;contractor id&gt;,&lt;stage id&gt;</c>).</summary>
    Last,
}

/// <summary>
/// How the history reads the audited tables (ADR 0027): the part each table's rows are about,
/// and the field of the history each recorded field becomes, or null where it means nothing to
/// the owner (keys of the parent, the moment of entry, the currency, which is always Rial).
/// Every field the audit records must be listed, so a column added later is a decision, not a
/// silent gap; a test checks it against what the audit writes.
/// </summary>
internal sealed record HistoryVocabulary(HistoryPart Part, OwnerKey Owner, IReadOnlyDictionary<string, HistoryFieldName?> Fields)
{
    /// <summary>
    /// A row that comes and goes while its part stays: a text in Arabic or English (ADR 0084), a print of a bag
    /// (ADR 0085). Its making is a change of the part, never the part's own making, nor its deletion the part's.
    /// </summary>
    public bool IsOptional { get; private init; }

    public static readonly IReadOnlyDictionary<string, HistoryVocabulary> Tables = new Dictionary<string, HistoryVocabulary>
    {
        [AuditedTables.Products] = new(HistoryPart.Model, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            // The number is the model's for good and shown on its page.
            ["number"] = null,
            ["categoryId"] = HistoryFieldName.Category,
            ["isActive"] = HistoryFieldName.Active,
            ["isInStore"] = HistoryFieldName.InStore,
            ["price"] = HistoryFieldName.Price,
            ["priceCurrency"] = null,
            ["widthCm"] = HistoryFieldName.Width,
            ["heightCm"] = HistoryFieldName.Height,
            ["depthCm"] = HistoryFieldName.Depth,
            ["strapCm"] = HistoryFieldName.Strap,
            ["createdAt"] = null,
        }),
        [AuditedTables.ProductTranslations] = new(HistoryPart.Model, OwnerKey.First, new Dictionary<string, HistoryFieldName?>
        {
            ["name"] = HistoryFieldName.Name,
            ["description"] = HistoryFieldName.Description,
        }),
        [AuditedTables.ProductSizes] = new(HistoryPart.Size, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            ["position"] = HistoryFieldName.Position,
            ["widthCm"] = HistoryFieldName.Width,
            ["heightCm"] = HistoryFieldName.Height,
            ["depthCm"] = HistoryFieldName.Depth,
            ["strapCm"] = HistoryFieldName.Strap,
            ["productId"] = null,
        }),
        [AuditedTables.ProductSizeTranslations] = new(HistoryPart.Size, OwnerKey.First, new Dictionary<string, HistoryFieldName?>
        {
            ["name"] = HistoryFieldName.Name,
        }),
        [AuditedTables.ProductPatterns] = new(HistoryPart.Pattern, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            // The number is the bag's label, for good.
            ["productId"] = null,
            ["number"] = null,
            ["fabricId"] = HistoryFieldName.Fabric,
            ["chosenColours"] = HistoryFieldName.Colours,
            ["isSoldOut"] = HistoryFieldName.SoldOut,
            ["createdAt"] = null,
        }),
        [AuditedTables.ProductPatternPrints] = new(HistoryPart.Pattern, OwnerKey.First, new Dictionary<string, HistoryFieldName?>
        {
            ["patternId"] = null,
            ["printId"] = HistoryFieldName.Print,
        })
        {
            IsOptional = true,
        },
        [AuditedTables.ProductPhotos] = new(HistoryPart.Photo, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            // Its bag is the photo's label; its size, and the colours guessed from it, say nothing to the
            // owner: the bag's colours are its first photo's, put right on the bag (11.4j, ADR 0071).
            ["productId"] = null,
            ["patternId"] = null,
            ["width"] = null,
            ["height"] = null,
            ["colours"] = null,
            ["position"] = HistoryFieldName.Position,
            ["addedAt"] = null,
            ["removedAt"] = HistoryFieldName.Removed,
        }),
        [AuditedTables.PieceRates] = new(HistoryPart.Rate, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            // The part is the rate's label (ADR 0033). The rates per stage, dropped in 2.0c with
            // their rows, named a model and a stage; no row is left to read their entries by.
            ["partId"] = null,
            ["amount"] = HistoryFieldName.Amount,
            ["currency"] = null,
            ["startsOn"] = HistoryFieldName.StartsOn,
            ["enteredAt"] = null,
        }),
        [AuditedTables.ProductParts] = new(HistoryPart.Part, OwnerKey.Whole, new Dictionary<string, HistoryFieldName?>
        {
            // The name is the part's label too; a rename is shown with the old name.
            ["name"] = HistoryFieldName.Name,
            ["place"] = HistoryFieldName.Place,
            ["stageId"] = HistoryFieldName.Stage,
            ["position"] = HistoryFieldName.Position,
            ["isActive"] = HistoryFieldName.Active,
            ["productId"] = null,
        }),
        [AuditedTables.Contractors] = new(HistoryPart.Contractor, OwnerKey.Whole, Person(hasStartDate: false)),
        [AuditedTables.ContractorStages] = new(HistoryPart.Stage, OwnerKey.Last, new Dictionary<string, HistoryFieldName?>
        {
            ["contractorId"] = null,
            ["stageId"] = null,
        }),
        [AuditedTables.Workers] = new(HistoryPart.Worker, OwnerKey.Whole, Person(hasStartDate: true)),
        [AuditedTables.WorkerStages] = new(HistoryPart.Stage, OwnerKey.Last, new Dictionary<string, HistoryFieldName?>
        {
            ["workerId"] = null,
            ["stageId"] = null,
        }),
    };

    /// <summary>The texts in the store's other languages, whose rows stand in the Persian ones' tables, by the table and the language.</summary>
    private static readonly Dictionary<(string Table, string Locale), HistoryVocabulary> InOtherLanguages = new()
    {
        [(AuditedTables.ProductTranslations, "ar")] = Text(HistoryPart.Model, HistoryFieldName.ArabicName, HistoryFieldName.ArabicDescription),
        [(AuditedTables.ProductTranslations, "en")] = Text(HistoryPart.Model, HistoryFieldName.EnglishName, HistoryFieldName.EnglishDescription),
        [(AuditedTables.ProductSizeTranslations, "ar")] = Text(HistoryPart.Size, HistoryFieldName.ArabicName, description: null),
        [(AuditedTables.ProductSizeTranslations, "en")] = Text(HistoryPart.Size, HistoryFieldName.EnglishName, description: null),
    };

    /// <summary>How an entry of the audit is read: by its table and, for a translation, by its language.</summary>
    public static HistoryVocabulary Of(AuditedChange change) =>
        InOtherLanguages.GetValueOrDefault((change.Table, change.Key[(change.Key.LastIndexOf(',') + 1)..])) ?? Tables[change.Table];

    private static HistoryVocabulary Text(HistoryPart part, HistoryFieldName name, HistoryFieldName? description) =>
        new(part, OwnerKey.First, new Dictionary<string, HistoryFieldName?> { ["name"] = name, ["description"] = description })
        {
            IsOptional = true,
        };

    public string OwnerOf(string key) => Owner switch
    {
        OwnerKey.First => key[..key.IndexOf(',', StringComparison.Ordinal)],
        OwnerKey.Last => key[(key.LastIndexOf(',') + 1)..],
        _ => key,
    };

    private static Dictionary<string, HistoryFieldName?> Person(bool hasStartDate)
    {
        var fields = new Dictionary<string, HistoryFieldName?>
        {
            ["fullName"] = HistoryFieldName.FullName,
            ["mobileNumber"] = HistoryFieldName.MobileNumber,
            ["notes"] = HistoryFieldName.Notes,
            ["iban"] = HistoryFieldName.Iban,
            ["isActive"] = HistoryFieldName.Active,
            ["createdAt"] = null,
        };

        if (hasStartDate)
        {
            fields["startDate"] = HistoryFieldName.StartDate;
        }

        return fields;
    }
}

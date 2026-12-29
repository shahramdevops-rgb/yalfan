using Yalfan.Domain.Common;

namespace Yalfan.Domain.Catalog;

public static class CatalogErrors
{
    public static readonly Error NameRequired = Error.Validation("catalog.name_required");

    public static readonly Error NameTooLong = Error.Validation("catalog.name_too_long");

    public static readonly Error DescriptionTooLong = Error.Validation("catalog.description_too_long");

    /// <summary>
    /// An English text with a letter, digit or mark of the Arabic script in it (ADR 0084): typed with the
    /// keyboard left on Persian.
    /// </summary>
    public static readonly Error TextNotEnglish = Error.Validation("catalog.text_not_english");

    /// <summary>Two sizes of one model with the same name.</summary>
    public static readonly Error SizeNameDuplicate = Error.Validation("catalog.size_name_duplicate");

    /// <summary>
    /// Another model, category, fabric or print already has this name, in Persian or in the language it was
    /// typed in (ADR 0084). The screen the request came from says which one.
    /// </summary>
    public static readonly Error NameTaken = Error.Conflict("catalog.name_taken");

    public static readonly Error ProductNotFound = Error.NotFound("catalog.product_not_found");

    public static readonly Error CategoryNotFound = Error.NotFound("catalog.category_not_found");

    public static readonly Error FabricNotFound = Error.NotFound("catalog.fabric_not_found");

    public static readonly Error PrintNotFound = Error.NotFound("catalog.print_not_found");

    /// <summary>A new model in a deactivated category (ADR 0022).</summary>
    public static readonly Error CategoryInactive = Error.Rule("catalog.category_inactive");

    /// <summary>A bag of the store put in a deactivated fabric; the bags already in it stay (ADR 0022).</summary>
    public static readonly Error FabricInactive = Error.Rule("catalog.fabric_inactive");

    /// <summary>A bag of the store given a deactivated print; the bags already with it keep it (ADR 0085).</summary>
    public static readonly Error PrintInactive = Error.Rule("catalog.print_inactive");

    /// <summary>The size is not one of this model's sizes.</summary>
    public static readonly Error SizeNotFound = Error.NotFound("catalog.size_not_found");

    /// <summary>A new size for a deactivated model: nothing new is made of it.</summary>
    public static readonly Error ProductInactive = Error.Rule("catalog.product_inactive");

    /// <summary>A model already has <see cref="Product.MaxSizes"/> sizes.</summary>
    public static readonly Error TooManySizes = Error.Rule("catalog.too_many_sizes");

    /// <summary>
    /// The new order of a model's sizes does not name each of them exactly once: it was made from
    /// an old copy, for example while another user added a size. The panel reloads the model.
    /// </summary>
    public static readonly Error SizeOrderOutdated = Error.Conflict("catalog.size_order_outdated");

    /// <summary>A price of zero or less; no price at all is sent as nothing (ADR 0079).</summary>
    public static readonly Error PriceNotPositive = Error.Validation("catalog.price_not_positive");

    /// <summary>A price of more than <see cref="Product.MaxPrice"/>.</summary>
    public static readonly Error PriceTooLarge = Error.Validation("catalog.price_too_large");

    /// <summary>
    /// The model's price is no longer the one the page was showing: someone else changed it meanwhile (Q.13,
    /// ADR 0079). The panel reads the model again and shows it.
    /// </summary>
    public static readonly Error PriceChanged = Error.Conflict("catalog.price_changed");

    /// <summary>A measure of a bag below 1 centimetre or above <see cref="BagMeasures.MaxCentimetres"/>; none is sent as nothing.</summary>
    public static readonly Error MeasureOutOfRange = Error.Validation("catalog.measure_out_of_range");

    /// <summary>
    /// The model's own measures, for a model that has sizes, which are measured one by one (ADR 0081): the
    /// page was opened before its first size was added. The panel reads the model again and shows its sizes.
    /// </summary>
    public static readonly Error MeasuresOfEachSize = Error.Conflict("catalog.measures_of_each_size");

    /// <summary>The model has no such bag in the store, or every photo of it has been taken off (task 11.4i).</summary>
    public static readonly Error PatternNotFound = Error.NotFound("catalog.pattern_not_found");

    /// <summary>
    /// Another bag of the model was made in the same moment and took the number this one was given (task
    /// 11.4i). The photo was not kept; sent again, it makes the next bag.
    /// </summary>
    public static readonly Error PatternMadeMeanwhile = Error.Conflict("catalog.pattern_made_meanwhile");

    /// <summary>
    /// A bag was given more colours than <see cref="PhotoColours.MostColours"/> (task 11.4j): more would put it
    /// under every colour of its print. The panel never offers a fourth.
    /// </summary>
    public static readonly Error TooManyColours = Error.Rule("catalog.too_many_colours");

    /// <summary>
    /// A bag was given more prints than <see cref="ProductPattern.MostPrints"/> (task 11.5d). The panel never
    /// offers a fourth.
    /// </summary>
    public static readonly Error TooManyPrints = Error.Rule("catalog.too_many_prints");

    /// <summary>A bag's colours name one of them twice: a request the panel never makes.</summary>
    public static readonly Error ColoursRepeated = Error.Validation("catalog.colours_repeated");

    /// <summary>The photo is not one of this model's, or of the store's first page, or was taken off.</summary>
    public static readonly Error PhotoNotFound = Error.NotFound("catalog.photo_not_found");

    /// <summary>The file is not a whole JPEG, PNG or WebP picture, or has more pixels than any camera makes.</summary>
    public static readonly Error PhotoUnreadable = Error.Validation("catalog.photo_unreadable");

    /// <summary>The file is heavier than the API takes.</summary>
    public static readonly Error PhotoTooLarge = Error.Validation("catalog.photo_too_large");

    /// <summary>
    /// Another photo has been put in this place of the store's first page since the panel read it, or in the same
    /// moment (task 11.4h). This one was not kept; the panel shows the one that is there.
    /// </summary>
    public static readonly Error PagePhotoPutMeanwhile = Error.Conflict("catalog.page_photo_put_meanwhile");

    /// <summary>
    /// Another wrote or took off this text of the bags' pages in the same moment (task 11.5e). This one was not kept.
    /// </summary>
    public static readonly Error StoreNoteChanged = Error.Conflict("catalog.store_note_changed");

    /// <summary>The bag already has <see cref="ProductPhoto.MaxPerPattern"/> photos.</summary>
    public static readonly Error TooManyPhotos = Error.Rule("catalog.too_many_photos");

    /// <summary>The new order of the photos does not name each of them exactly once: it was made from an old copy.</summary>
    public static readonly Error PhotoOrderOutdated = Error.Conflict("catalog.photo_order_outdated");

    /// <summary>
    /// The store was asked in a language it does not have (ADR 0060). The language is part of the
    /// store's address, so this is a page that does not exist.
    /// </summary>
    public static readonly Error StoreLocaleUnknown = Error.NotFound("store.locale_unknown");

    /// <summary>
    /// No bag with this number is shown in the store: no model has it, or its model is not shown
    /// (ADR 0060). One answer for both, so the store never tells which models exist.
    /// </summary>
    public static readonly Error StoreBagNotFound = Error.NotFound("store.bag_not_found");
}

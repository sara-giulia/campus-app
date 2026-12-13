namespace CampusMarket.ML.DatasetGenerator;

// How a spam pattern prices its listing.
//  - Absurd: the loud prices of the original patterns (1 leu, 5-49 lei or 50000-99999 lei);
//    a disguised row keeps the price of the item it imitates.
//  - TooCheap: "too good to be true", a fraction of what the item is worth.
//  - Plausible: an ordinary price, so the price alone gives nothing away.
public enum SpamPrice
{
    Absurd,
    TooCheap,
    Plausible,
}

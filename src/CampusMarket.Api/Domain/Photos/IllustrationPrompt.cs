using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using CampusMarket.Api.Domain.Listings;

namespace CampusMarket.Api.Domain.Photos;

// The English prompt for an AI illustration of a listing without photos ("vând pisică" → "simple flat
// cartoon illustration of a cat, ..."). The subject comes from an LLM when one is set up, and from Simple
// otherwise or when the LLM fails. Simple keeps only the words it knows (a small Romanian → English
// list of things students sell), so a name, a phone number, a brand or a link can never reach the
// picture; RemovePersonalData cleans the text before it is sent to the LLM. The picture never has text.
public static partial class IllustrationPrompt
{
    public const string Style =
        "plain light background, soft colors, centered, no text, no letters, no logos, no watermark";

    public const int MaxSubjectLength = 80;
    public const int MaxSubjectWords = 10;

    private const string Removed = " ";

    // Words of an LLM answer that is not a subject ("Sorry, I cannot ...").
    private static readonly HashSet<string> Refusals = ["sorry", "cannot", "can't", "unable", "i", "i'm"];

    // The default subject of a category, when no known word is found.
    private static readonly Dictionary<Category, string> CategorySubjects = new()
    {
        [Category.Textbook] = "a stack of textbooks",
        [Category.Notes] = "a notebook with handwritten notes",
        [Category.Electronics] = "an electronic gadget",
        [Category.LabEquipment] = "laboratory equipment on a table",
        [Category.Other] = "a cardboard box with student items"
    };

    // Romanian words (without diacritics, with their usual forms) → the thing in English. Prefix goes
    // before a topic ("handwritten" + math + "notes"); only books and notes take a topic.
    private static readonly Dictionary<string, Noun> Nouns = BuildNouns(
    [
        // pets and animals
        (new Noun("", "cat"), "pisica pisici pisicuta pisicute pisoi pisoiul pisoias motan"),
        (new Noun("", "dog"), "caine caini catel catelus catei cainele"),
        (new Noun("", "parrot"), "papagal papagali perus perusi"),
        (new Noun("", "hamster"), "hamster hamsteri"),
        (new Noun("", "rabbit"), "iepure iepuras iepurasi"),
        (new Noun("", "fish", Plural: true), "pesti pestisori"),
        (new Noun("", "aquarium"), "acvariu acvariul"),
        (new Noun("", "pet cage"), "cusca custi"),
        // books and notes
        (new Noun("", "textbook", TakesTopic: true), "manual manualul manuale"),
        (new Noun("", "book", TakesTopic: true), "carte cartea carti"),
        (new Noun("", "exercise workbook", TakesTopic: true), "culegere culegerea culegeri"),
        (new Noun("printed", "lecture notes", Plural: true, TakesTopic: true), "curs cursul cursuri"),
        (new Noun("handwritten", "notes", Plural: true, TakesTopic: true), "notite notitele notita"),
        (new Noun("", "notebook", TakesTopic: true), "caiet caietul caiete agenda"),
        (new Noun("", "dictionary"), "dictionar dictionarul"),
        (new Noun("", "atlas"), "atlas"),
        // electronics
        (new Noun("", "laptop"), "laptop laptopul laptopuri notebook"),
        (new Noun("", "calculator"), "calculator calculatorul"),
        (new Noun("", "smartphone"), "telefon telefonul telefoane smartphone iphone"),
        (new Noun("", "tablet"), "tableta tablete ipad"),
        (new Noun("computer", "monitor"), "monitor monitorul monitoare"),
        (new Noun("", "keyboard"), "tastatura tastaturi"),
        (new Noun("computer", "mouse"), "mouse mouseul"),
        (new Noun("", "headphones", Plural: true), "casti castile"),
        (new Noun("", "speakers", Plural: true), "boxe boxa boxele"),
        (new Noun("", "printer"), "imprimanta imprimante"),
        (new Noun("wifi", "router"), "router routerul"),
        (new Noun("", "charger"), "incarcator incarcatorul"),
        (new Noun("", "cable"), "cablu cabluri"),
        (new Noun("", "solid state drive"), "ssd"),
        (new Noun("", "hard disk drive"), "hdd hard"),
        (new Noun("", "hub"), "hub"),
        (new Noun("", "battery"), "baterie acumulator"),
        (new Noun("", "video game console"), "consola playstation xbox"),
        (new Noun("", "game controller"), "controller maneta"),
        (new Noun("", "television"), "televizor tv"),
        (new Noun("", "wristwatch"), "ceas ceasul"),
        (new Noun("", "smartwatch"), "smartwatch"),
        (new Noun("", "webcam"), "webcam"),
        (new Noun("", "electronic components", Plural: true), "componente"),
        (new Noun("", "breadboard"), "breadboard"),
        (new Noun("", "microcontroller board"), "arduino raspberry"),
        // lab and drawing
        (new Noun("digital", "multimeter"), "multimetru multimetrul"),
        (new Noun("", "oscilloscope"), "osciloscop osciloscopul"),
        (new Noun("", "pipette"), "pipeta pipete"),
        (new Noun("", "test tubes", Plural: true), "eprubeta eprubete"),
        (new Noun("", "microscope"), "microscop microscopul"),
        (new Noun("white", "lab coat"), "halat halatul"),
        (new Noun("", "resistors", Plural: true), "rezistente rezistori"),
        (new Noun("", "drawing compass"), "compas compasul"),
        (new Noun("", "ruler"), "rigla rigle"),
        (new Noun("", "set square"), "echer"),
        (new Noun("", "protractor"), "raportor"),
        // home, sport, clothes
        (new Noun("", "bike"), "bicicleta biciclete"),
        (new Noun("", "kick scooter"), "trotineta trotinete"),
        (new Noun("", "desk"), "birou biroul"),
        (new Noun("", "chair"), "scaun scaunul scaune"),
        (new Noun("", "desk lamp"), "lampa veioza"),
        (new Noun("", "table"), "masa"),
        (new Noun("", "wardrobe"), "dulap"),
        (new Noun("", "shelf"), "raft rafturi"),
        (new Noun("", "mattress"), "saltea"),
        (new Noun("", "pillow"), "perna perne"),
        (new Noun("", "blanket"), "patura paturi"),
        (new Noun("small", "fridge"), "frigider"),
        (new Noun("electric", "kettle"), "fierbator ceainic"),
        (new Noun("", "coffee machine"), "cafetiera espressor expresor"),
        (new Noun("", "vacuum cleaner"), "aspirator"),
        (new Noun("", "electric fan"), "ventilator"),
        (new Noun("", "backpack"), "rucsac ghiozdan"),
        (new Noun("", "bag"), "geanta genti"),
        (new Noun("", "suitcase"), "valiza troler troller"),
        (new Noun("", "jacket"), "geaca geci"),
        (new Noun("", "shoes", Plural: true), "pantofi"),
        (new Noun("", "sneakers", Plural: true), "adidasi"),
        (new Noun("", "t-shirt"), "tricou tricouri"),
        (new Noun("", "hoodie"), "hanorac"),
        (new Noun("", "dress"), "rochie"),
        (new Noun("acoustic", "guitar"), "chitara"),
        (new Noun("", "ball"), "minge mingi"),
        (new Noun("", "tennis racket"), "racheta"),
        (new Noun("", "dumbbells", Plural: true), "gantere"),
        (new Noun("", "potted plant"), "planta plante ghiveci"),
        (new Noun("", "sofa"), "canapea canapele"),
        (new Noun("", "umbrella"), "umbrela umbrele"),
        (new Noun("", "cooking pots", Plural: true), "oale oala cratite"),
        (new Noun("", "duvet"), "plapuma plapume pilota")
    ]);

    // Two words that are one thing ("camera web"). Matched before the single words, "de" left out.
    private static readonly Dictionary<(string, string), Noun> TwoWordNouns = new()
    {
        [("camera", "web")] = new Noun("", "webcam"),
        [("suport", "curs")] = new Noun("printed", "lecture notes", Plural: true, TakesTopic: true),
        [("suport", "laptop")] = new Noun("", "laptop stand"),
        [("aparat", "foto")] = new Noun("", "photo camera"),
        [("memorie", "ram")] = new Noun("", "RAM memory stick"),
        [("uscator", "par")] = new Noun("", "hair dryer"),
        [("suport", "telefon")] = new Noun("", "phone stand"),
        [("incarcator", "laptop")] = new Noun("", "laptop charger"),
        [("incarcator", "telefon")] = new Noun("", "phone charger"),
        [("trusa", "desen")] = new Noun("", "technical drawing set"),
        [("lampa", "birou")] = new Noun("", "desk lamp"),
        [("ochelari", "protectie")] = new Noun("", "safety goggles"),
        [("hard", "disk")] = new Noun("", "hard disk drive"),
        [("pantofi", "sport")] = new Noun("", "sneakers", Plural: true)
    };

    // Colours go first, then the kind ("a red mountain bike").
    private static readonly Dictionary<string, string> Colours = BuildWords(
    [
        ("red", "rosu rosie rosii rosi"),
        ("blue", "albastru albastra albastri albastre"),
        ("green", "verde verzi"),
        ("black", "negru neagra negri negre"),
        ("white", "alb alba albi albe"),
        ("yellow", "galben galbena galbeni galbene"),
        ("grey", "gri"),
        ("pink", "roz"),
        ("purple", "mov"),
        ("orange", "portocaliu portocalie"),
        ("brown", "maro")
    ]);

    private static readonly Dictionary<string, string> Kinds = BuildWords(
    [
        ("scientific", "stiintific stiintifica"),
        ("mechanical", "mecanica mecanic"),
        ("wireless", "wireless"),
        ("bluetooth", "bluetooth"),
        ("USB", "usb"),
        ("HDMI", "hdmi"),
        ("portable", "portabil portabila"),
        ("foldable", "pliabil pliabila pliant"),
        ("ergonomic", "ergonomic ergonomica"),
        ("graduated", "gradata gradat"),
        ("mountain", "mtb"),
        ("gaming", "gaming"),
        ("electric", "electrica electric"),
        ("wooden", "lemn"),
        ("small", "mic mica"),
        ("large", "mare")
    ]);

    // The subject of a book or of notes ("Manual Chimie generala" → "a chemistry textbook").
    private static readonly Dictionary<string, string> Topics = BuildWords(
    [
        ("math", "matematica analiza algebra geometrie statistica probabilitati grafurilor grafuri"),
        ("physics", "fizica"),
        ("chemistry", "chimie"),
        ("biology", "biologie"),
        ("programming", "programare algoritmi java python poo"),
        ("computer networks", "retele"),
        ("database", "baze sql"),
        ("electronics", "electronica"),
        ("operating systems", "operare"),
        ("economics", "economie"),
        ("law", "drept"),
        ("medicine", "medicina anatomie"),
        ("English", "engleza"),
        ("history", "istorie")
    ]);

    // Words that put a second thing in the subject ("compas si rigla", "breadboard plus componente").
    private static readonly HashSet<string> Joins = ["si", "plus", "cu"];

    // The prompt without an LLM.
    public static string Simple(string title, string? description, Category category) =>
        FromSubject(SimpleSubject(title, description, category));

    // "simple flat cartoon illustration of <subject>, <Style>".
    public static string FromSubject(string subject) => $"simple flat cartoon illustration of {subject}, {Style}";

    // The thing being sold, from the title, else from the description, else the category's default.
    public static string SimpleSubject(string title, string? description, Category category) =>
        SubjectOf(title) ?? SubjectOf(description) ?? CategorySubjects[category];

    // The subject an LLM answered, or null when it cannot be used as is: empty, too long, more than one
    // line, not plain English letters (an untranslated Romanian word, a model number, a price), or a refusal.
    public static string? CleanSubject(string? answer)
    {
        if (string.IsNullOrWhiteSpace(answer))
            return null;

        var subject = RemovePersonalData(answer.Trim()).Trim().Trim('"', '\'', '.', ' ');
        if (subject.Length == 0 || subject.Length > MaxSubjectLength || !SubjectCharacters().IsMatch(subject))
            return null;

        var words = subject.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (words.Length > MaxSubjectWords || words.Any(w => Refusals.Contains(w.Trim(',').ToLowerInvariant())))
            return null;

        return string.Join(' ', words);
    }

    // Emails, links, phone numbers and @handles taken out, so they are never sent to the LLM.
    public static string RemovePersonalData(string text)
    {
        var cleaned = Emails().Replace(text, Removed);
        cleaned = Links().Replace(cleaned, Removed);
        cleaned = Phones().Replace(cleaned, Removed);
        cleaned = Handles().Replace(cleaned, Removed);
        return MultipleSpaces().Replace(cleaned, " ").Trim();
    }

    private static string? SubjectOf(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return null;

        var words = Words(RemovePersonalData(text));
        var nouns = new List<Noun>();
        string? colour = null, kind = null, topic = null;
        var joined = false;

        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (i + 1 < words.Count && TwoWordNouns.TryGetValue((word, words[i + 1]), out var pair))
            {
                joined = AddNoun(nouns, pair, joined);
                i++;
                continue;
            }

            if (Nouns.TryGetValue(word, out var noun))
                joined = AddNoun(nouns, noun, joined);
            else if (Joins.Contains(word) && nouns.Count == 1)
                joined = true;
            else if (colour is null && Colours.TryGetValue(word, out var c))
                colour = c;
            else if (kind is null && Kinds.TryGetValue(word, out var k))
                kind = k;
            else if (topic is null && Topics.TryGetValue(word, out var t))
                topic = t;
        }

        if (nouns.Count == 0)
            return null;

        var first = Describe(nouns[0], colour, kind, topic);
        return nouns.Count == 1 ? first : $"{first} and {Describe(nouns[1], null, null, null)}";
    }

    // The first noun is always kept; a second one only right after "si", "plus" or "cu".
    private static bool AddNoun(List<Noun> nouns, Noun noun, bool joined)
    {
        if (nouns.Count == 0 || (joined && nouns.Count == 1 && nouns[0] != noun))
            nouns.Add(noun);

        return false;
    }

    // "a red mountain bike", "handwritten math notes", "an ergonomic chair".
    private static string Describe(Noun noun, string? colour, string? kind, string? topic)
    {
        var parts = new List<string>();
        if (colour is not null)
            parts.Add(colour);
        if (kind is not null && !noun.Head.Contains(kind, StringComparison.OrdinalIgnoreCase)
            && !noun.Prefix.Contains(kind, StringComparison.OrdinalIgnoreCase))
            parts.Add(kind);
        if (noun.Prefix.Length > 0)
            parts.Add(noun.Prefix);
        if (topic is not null && noun.TakesTopic)
            parts.Add(topic);
        parts.Add(noun.Head);

        var phrase = string.Join(' ', parts);
        if (noun.Plural)
            return phrase;

        return (StartsWithVowelSound(phrase) ? "an " : "a ") + phrase;
    }

    // "an ergonomic chair", "an English textbook", "an umbrella", "an HDMI cable" (said "aitch"), but "a USB
    // hub" and "a RAM memory stick". Every first word comes from the lists above and has 2 letters or more.
    private static bool StartsWithVowelSound(string phrase)
    {
        var first = phrase.Split(' ')[0];
        return first.All(char.IsUpper)
            ? "AEFHILMNOSX".Contains(first[0]) && first != "RAM"
            : "aeiou".Contains(char.ToLowerInvariant(first[0]));
    }

    // Lower case, without diacritics (ș → s, ă → a), split on anything that is not a letter or a digit;
    // "de" is left out, so "lampa de birou" is the same as "lampa birou".
    private static List<string> Words(string text)
    {
        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark)
                continue;
            plain.Append(char.IsLetterOrDigit(ch) ? ch : ' ');
        }

        return plain.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w != "de")
            .ToList();
    }

    private static Dictionary<string, Noun> BuildNouns((Noun Noun, string Forms)[] entries)
    {
        var nouns = new Dictionary<string, Noun>(StringComparer.Ordinal);
        foreach (var (noun, forms) in entries)
            foreach (var form in forms.Split(' '))
                nouns.TryAdd(form, noun);
        return nouns;
    }

    private static Dictionary<string, string> BuildWords((string English, string Forms)[] entries)
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (english, forms) in entries)
            foreach (var form in forms.Split(' '))
                words.TryAdd(form, english);
        return words;
    }

    private sealed record Noun(string Prefix, string Head, bool Plural = false, bool TakesTopic = false);

    [GeneratedRegex(@"[\w.+-]+@[\w-]+(\.[\w-]+)+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Emails();

    [GeneratedRegex(@"(https?://|www\.)\S+|\b[\w-]+\.(ro|com|net|org|eu|io|me|ly)\b(/\S*)?",
        RegexOptions.IgnoreCase, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Links();

    // A Romanian mobile (07xx xxx xxx, +40 7xx ...) or any run of 8+ digits with spaces, dots or dashes.
    [GeneratedRegex(@"\+?\d[\d\s./-]{6,}\d", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Phones();

    [GeneratedRegex(@"@\w+", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex Handles();

    [GeneratedRegex(@"\s{2,}", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex MultipleSpaces();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z ,'-]*$", RegexOptions.None, matchTimeoutMilliseconds: 1000)]
    private static partial Regex SubjectCharacters();
}

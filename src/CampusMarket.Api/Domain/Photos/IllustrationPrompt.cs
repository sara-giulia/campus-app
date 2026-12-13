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

    // The word lists are text, one thing per line, so the list stays easy to read and to extend. A noun
    // line is "English | prefix | flags | Romanian forms": the prefix goes before a topic ("handwritten" +
    // math + "notes"), flag P is a plural, flag T a thing that takes a topic (books and notes); "#" starts
    // a comment. The Romanian forms are without diacritics, with their usual endings.
    private const string NounList = """
        # pets and animals
        cat | | | pisica pisici pisicuta pisicute pisoi pisoiul pisoias motan
        dog | | | caine caini catel catelus catei cainele
        parrot | | | papagal papagali perus perusi
        hamster | | | hamster hamsteri
        rabbit | | | iepure iepuras iepurasi
        fish | | P | pesti pestisori
        aquarium | | | acvariu acvariul
        pet cage | | | cusca custi
        # books and notes
        textbook | | T | manual manualul manuale
        book | | T | carte cartea carti
        exercise workbook | | T | culegere culegerea culegeri
        lecture notes | printed | PT | curs cursul cursuri
        notes | handwritten | PT | notite notitele notita
        notebook | | T | caiet caietul caiete agenda
        dictionary | | | dictionar dictionarul
        atlas | | | atlas
        # electronics
        laptop | | | laptop laptopul laptopuri notebook
        calculator | | | calculator calculatorul
        smartphone | | | telefon telefonul telefoane smartphone iphone
        tablet | | | tableta tablete ipad
        monitor | computer | | monitor monitorul monitoare
        keyboard | | | tastatura tastaturi
        mouse | computer | | mouse mouseul
        headphones | | P | casti castile
        speakers | | P | boxe boxa boxele
        printer | | | imprimanta imprimante
        router | wifi | | router routerul
        charger | | | incarcator incarcatorul
        cable | | | cablu cabluri
        solid state drive | | | ssd
        hard disk drive | | | hdd hard
        hub | | | hub
        battery | | | baterie acumulator
        video game console | | | consola playstation xbox
        game controller | | | controller maneta
        television | | | televizor tv
        wristwatch | | | ceas ceasul
        smartwatch | | | smartwatch
        webcam | | | webcam
        electronic components | | P | componente
        breadboard | | | breadboard
        microcontroller board | | | arduino raspberry
        # lab and drawing
        multimeter | digital | | multimetru multimetrul
        oscilloscope | | | osciloscop osciloscopul
        pipette | | | pipeta pipete
        test tubes | | P | eprubeta eprubete
        microscope | | | microscop microscopul
        lab coat | white | | halat halatul
        resistors | | P | rezistente rezistori
        drawing compass | | | compas compasul
        ruler | | | rigla rigle
        set square | | | echer
        protractor | | | raportor
        # home, sport, clothes
        bike | | | bicicleta biciclete
        kick scooter | | | trotineta trotinete
        desk | | | birou biroul
        chair | | | scaun scaunul scaune
        desk lamp | | | lampa veioza
        table | | | masa
        wardrobe | | | dulap
        shelf | | | raft rafturi
        mattress | | | saltea
        pillow | | | perna perne
        blanket | | | patura paturi
        fridge | small | | frigider
        kettle | electric | | fierbator ceainic
        coffee machine | | | cafetiera espressor expresor
        vacuum cleaner | | | aspirator
        electric fan | | | ventilator
        backpack | | | rucsac ghiozdan
        bag | | | geanta genti
        suitcase | | | valiza troler troller
        jacket | | | geaca geci
        shoes | | P | pantofi
        sneakers | | P | adidasi
        t-shirt | | | tricou tricouri
        hoodie | | | hanorac
        dress | | | rochie
        guitar | acoustic | | chitara
        ball | | | minge mingi
        tennis racket | | | racheta
        dumbbells | | P | gantere
        potted plant | | | planta plante ghiveci
        sofa | | | canapea canapele
        umbrella | | | umbrela umbrele
        cooking pots | | P | oale oala cratite
        duvet | | | plapuma plapume pilota
        """;

    // Two words that are one thing ("camera web"), the same columns. Matched before the single words, "de"
    // left out.
    private const string TwoWordNounList = """
        webcam | | | camera web
        lecture notes | printed | PT | suport curs
        laptop stand | | | suport laptop
        photo camera | | | aparat foto
        RAM memory stick | | | memorie ram
        hair dryer | | | uscator par
        phone stand | | | suport telefon
        laptop charger | | | incarcator laptop
        phone charger | | | incarcator telefon
        technical drawing set | | | trusa desen
        desk lamp | | | lampa birou
        safety goggles | | | ochelari protectie
        hard disk drive | | | hard disk
        sneakers | | P | pantofi sport
        """;

    // "English | Romanian forms". Colours go first, then the kind ("a red mountain bike").
    private const string ColourList = """
        red | rosu rosie rosii rosi
        blue | albastru albastra albastri albastre
        green | verde verzi
        black | negru neagra negri negre
        white | alb alba albi albe
        yellow | galben galbena galbeni galbene
        grey | gri
        pink | roz
        purple | mov
        orange | portocaliu portocalie
        brown | maro
        """;

    private const string KindList = """
        scientific | stiintific stiintifica
        mechanical | mecanica mecanic
        wireless | wireless
        bluetooth | bluetooth
        USB | usb
        HDMI | hdmi
        portable | portabil portabila
        foldable | pliabil pliabila pliant
        ergonomic | ergonomic ergonomica
        graduated | gradata gradat
        mountain | mtb
        gaming | gaming
        electric | electrica electric
        wooden | lemn
        small | mic mica
        large | mare
        """;

    // The subject of a book or of notes ("Manual Chimie generala" → "a chemistry textbook").
    private const string TopicList = """
        math | matematica analiza algebra geometrie statistica probabilitati grafurilor grafuri
        physics | fizica
        chemistry | chimie
        biology | biologie
        programming | programare algoritmi java python poo
        computer networks | retele
        database | baze sql
        electronics | electronica
        operating systems | operare
        economics | economie
        law | drept
        medicine | medicina anatomie
        English | engleza
        history | istorie
        """;

    private static readonly Dictionary<string, Noun> Nouns = BuildNouns(NounList);

    private static readonly Dictionary<(string, string), Noun> TwoWordNouns =
        ParseNouns(TwoWordNounList).ToDictionary(e => (e.Forms[0], e.Forms[1]), e => e.Noun);

    private static readonly Dictionary<string, string> Colours = BuildWords(ColourList);

    private static readonly Dictionary<string, string> Kinds = BuildWords(KindList);

    private static readonly Dictionary<string, string> Topics = BuildWords(TopicList);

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
        // Stryker disable once Boolean : AddNoun short-circuits on nouns.Count == 0 and returns false, so the initial value of joined is never observable
        var joined = false;

        for (var i = 0; i < words.Count; i++)
        {
            var word = words[i];
            if (i + 1 < words.Count && TwoWordNouns.TryGetValue((word, words[i + 1]), out var pair))
            {
                joined = AddNoun(nouns, pair, joined);
                // Stryker disable once Statement : no second word of a two-word noun is also a single noun, join, colour, kind or topic, so skipping i++ changes nothing
                i++;
                // Stryker disable once Statement : the first word of a two-word noun either is not a single noun or maps to the same noun, and AddNoun just returned false, so falling through adds nothing
                continue;
            }

            if (Nouns.TryGetValue(word, out var noun))
                joined = AddNoun(nouns, noun, joined);
            else if (Joins.Contains(word) && nouns.Count == 1)
                joined = true;
            else if (colour is null && Colours.TryGetValue(word, out var matchedColour))
                colour = matchedColour;
            else if (kind is null && Kinds.TryGetValue(word, out var matchedKind))
                kind = matchedKind;
            else if (topic is null && Topics.TryGetValue(word, out var matchedTopic))
                topic = matchedTopic;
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
    // Stryker disable Linq,String : every first word is either all-upper (acronyms) or all-lower so All and Any agree on IsUpper; "RAM" is a defensive guard, but R is not in "AEFHILMNOSX" so the literal is never observable
    private static bool StartsWithVowelSound(string phrase)
    {
        var first = phrase.Split(' ')[0];
        return first.All(char.IsUpper)
            ? "AEFHILMNOSX".Contains(first[0]) && first != "RAM"
            : "aeiou".Contains(char.ToLowerInvariant(first[0]));
    }
    // Stryker restore Linq,String

    // Lower case, without diacritics (ș → s, ă → a), split on anything that is not a letter or a digit;
    // "de" is left out, so "lampa de birou" is the same as "lampa birou".
    private static List<string> Words(string text)
    {
        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var plain = new StringBuilder(decomposed.Length);
        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
                continue;
            plain.Append(char.IsLetterOrDigit(character) ? character : ' ');
        }

        return plain.ToString()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w != "de")
            .ToList();
    }

    // The first line that has a form wins, so a form is never read twice.
    private static Dictionary<string, Noun> BuildNouns(string list)
    {
        var nouns = new Dictionary<string, Noun>(StringComparer.Ordinal);
        foreach (var (noun, forms) in ParseNouns(list))
            foreach (var form in forms)
                nouns.TryAdd(form, noun);
        return nouns;
    }

    private static Dictionary<string, string> BuildWords(string list)
    {
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var fields in Rows(list))
            foreach (var form in fields[1].Split(' ', StringSplitOptions.RemoveEmptyEntries))
                words.TryAdd(form, fields[0]);
        return words;
    }

    private static IEnumerable<(Noun Noun, string[] Forms)> ParseNouns(string list) =>
        Rows(list).Select(f => (
            new Noun(f[1], f[0], Plural: f[2].Contains('P'), TakesTopic: f[2].Contains('T')),
            f[3].Split(' ', StringSplitOptions.RemoveEmptyEntries)));

    // The lines of a list, without the empty ones and the "#" comments, split on "|".
    // Stryker disable once Bitwise : raw-string literals strip the indent and have no blank lines or trailing whitespace, so RemoveEmptyEntries & TrimEntries (= None) yields the same rows
    private static IEnumerable<string[]> Rows(string list) =>
        list.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(line => !line.StartsWith('#'))
            .Select(line => line.Split('|', StringSplitOptions.TrimEntries));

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

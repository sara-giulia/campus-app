using CampusMarket.Api.Domain.Listings;
using CampusMarket.Api.Domain.Photos;

namespace CampusMarket.UnitTests.Domain.Photos;

public class IllustrationPromptTests
{
    private const string ExpectedStyle =
        "plain light background, soft colors, centered, no text, no letters, no logos, no watermark";

    [Fact]
    public void Given_Constant_When_ReadingStyle_Then_ReturnsTheFixedStyle()
    {
        var style = IllustrationPrompt.Style;

        style.Should().Be(ExpectedStyle);
    }

    [Fact]
    public void Given_Subject_When_BuildingFromSubject_Then_ReturnsCartoonPromptWithStyle()
    {
        var prompt = IllustrationPrompt.FromSubject("a cat");

        prompt.Should().Be($"simple flat cartoon illustration of a cat, {ExpectedStyle}");
    }

    [Fact]
    public void Given_Listing_When_BuildingSimple_Then_ReturnsPromptOfItsSimpleSubject()
    {
        var prompt = IllustrationPrompt.Simple("Vând pisică", null, Category.Other);

        prompt.Should().Be($"simple flat cartoon illustration of a cat, {ExpectedStyle}");
    }

    [Theory]
    [InlineData("Vând pisică", "a cat")]
    [InlineData("vand pisicuta persana, sunati la 0722 123 456", "a cat")]
    [InlineData("Bicicleta MTB rosie pentru campus", "a red mountain bike")]
    [InlineData("Bicicletă roșie de oraș", "a red bike")]
    [InlineData("Manual Chimie generala", "a chemistry textbook")]
    [InlineData("Manual Sisteme de operare Linux", "an operating systems textbook")]
    [InlineData("Culegere algebra liniara", "a math exercise workbook")]
    [InlineData("Curs Retele de calculatoare", "printed computer networks lecture notes")]
    [InlineData("Notite curs retele de calculatoare", "handwritten computer networks notes")]
    [InlineData("Notițe curs chimie organică", "handwritten chemistry notes")]
    [InlineData("Casti wireless aproape noi", "wireless headphones")]
    [InlineData("Tastatura mecanica Keychron K2", "a mechanical keyboard")]
    [InlineData("Mouse Logitech MX Master 3", "a computer mouse")]
    [InlineData("Camera web Logitech C920", "a webcam")]
    [InlineData("Memorie RAM DDR4 16GB laptop", "a RAM memory stick")]
    [InlineData("Suport telefon pentru birou", "a phone stand")]
    [InlineData("Incarcator laptop universal 90W", "a laptop charger")]
    [InlineData("Incarcator de telefon", "a phone charger")]
    [InlineData("Hub USB-C multiport HDMI SD", "a USB hub")]
    [InlineData("Cablu HDMI 2 metri", "an HDMI cable")]
    [InlineData("Calculator stiintific Casio FX-991", "a scientific calculator")]
    [InlineData("Multimetru digital Uni-T", "a digital multimeter")]
    [InlineData("Compas si rigla tehnica profesionala", "a drawing compass and a ruler")]
    [InlineData("Breadboard plus set componente Arduino", "a breadboard and electronic components")]
    [InlineData("Set rezistente laborator electronica", "resistors")]
    [InlineData("Scaun ergonomic pentru invatat", "an ergonomic chair")]
    [InlineData("Lampa de birou cu LED reglabil", "a desk lamp")]
    [InlineData("Set de perne si plapuma pentru cămin", "a pillow and a duvet")]
    [InlineData("Pantofi sport alergare marime 42", "sneakers")]
    [InlineData("Umbrela de ploaie neagra", "a black umbrella")]
    [InlineData("Hanorac negru mărimea M, scrieți pe ana.pop@gmail.com", "a black hoodie")]
    [InlineData("Iphone 12 pe www.olx.ro/abc", "a smartphone")]
    [InlineData("Trotineta electrica pliabila", "an electric kick scooter")]
    [InlineData("Vând canapea extensibilă", "a sofa")]
    [InlineData("Laptop Dell Latitude 5490", "a laptop")]
    public void Given_Title_When_GettingSimpleSubject_Then_ReturnsEnglishSubject(string title, string expected)
    {
        var subject = IllustrationPrompt.SimpleSubject(title, null, Category.Other);

        subject.Should().Be(expected);
    }

    [Theory]
    [InlineData("Laptop si incarcator", "a laptop and a charger")]
    [InlineData("Laptop incarcator", "a laptop")]
    [InlineData("Pisica si pisoi", "a cat")]
    [InlineData("Compas si rigla si echer", "a drawing compass and a ruler")]
    [InlineData("Si laptop", "a laptop")]
    [InlineData("Laptop si incarcator telefon", "a laptop and a phone charger")]
    [InlineData("Laptop si mouse negru", "a black laptop and a computer mouse")]
    [InlineData("Laptop plus mouse", "a laptop and a computer mouse")]
    [InlineData("Laptop cu mouse", "a laptop and a computer mouse")]
    public void Given_TitleWithTwoNouns_When_GettingSimpleSubject_Then_KeepsSecondOnlyAfterAJoin(string title, string expected)
    {
        var subject = IllustrationPrompt.SimpleSubject(title, null, Category.Other);

        subject.Should().Be(expected);
    }

    [Theory]
    [InlineData("Fierbator electric", "an electric kettle")]
    [InlineData("Ventilator electric", "an electric fan")]
    [InlineData("Pipeta chimie", "a pipette")]
    [InlineData("Bicicleta rosie neagra", "a red bike")]
    [InlineData("Tastatura mecanica wireless", "a mechanical keyboard")]
    [InlineData("Manual chimie fizica", "a chemistry textbook")]
    [InlineData("Manual", "a textbook")]
    [InlineData("Manual engleza", "an English textbook")]
    [InlineData("Umbrela", "an umbrella")]
    public void Given_TitleWithColourKindOrTopic_When_GettingSimpleSubject_Then_DescribesOnlyTheFirstNoun(string title, string expected)
    {
        var subject = IllustrationPrompt.SimpleSubject(title, null, Category.Other);

        subject.Should().Be(expected);
    }

    [Fact]
    public void Given_TitleWithoutKnownNoun_When_GettingSimpleSubject_Then_UsesTheDescription()
    {
        var subject = IllustrationPrompt.SimpleSubject("Ceva frumos", "Vand o pisica", Category.Other);

        subject.Should().Be("a cat");
    }

    [Fact]
    public void Given_WhitespaceTitle_When_GettingSimpleSubject_Then_UsesTheDescription()
    {
        var subject = IllustrationPrompt.SimpleSubject("   ", "Vand o pisica", Category.Other);

        subject.Should().Be("a cat");
    }

    [Fact]
    public void Given_TitleWithKnownNoun_When_GettingSimpleSubject_Then_IgnoresTheDescription()
    {
        var subject = IllustrationPrompt.SimpleSubject("Vand laptop", "Vand o pisica", Category.Other);

        subject.Should().Be("a laptop");
    }

    [Theory]
    [InlineData(Category.Textbook, "a stack of textbooks")]
    [InlineData(Category.Notes, "a notebook with handwritten notes")]
    [InlineData(Category.Electronics, "an electronic gadget")]
    [InlineData(Category.LabEquipment, "laboratory equipment on a table")]
    [InlineData(Category.Other, "a cardboard box with student items")]
    public void Given_NoKnownWord_When_GettingSimpleSubject_Then_ReturnsTheCategoryDefault(Category category, string expected)
    {
        var subject = IllustrationPrompt.SimpleSubject("Ceva frumos", "Pret bun, sunati la 0722 123 456", category);

        subject.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Given_NoKnownTitleAndNoDescription_When_GettingSimpleSubject_Then_ReturnsTheCategoryDefault(string? description)
    {
        var subject = IllustrationPrompt.SimpleSubject("Ceva frumos", description, Category.Textbook);

        subject.Should().Be("a stack of textbooks");
    }

    [Fact]
    public void Given_TextWithEveryKindOfPersonalData_When_RemovingPersonalData_Then_RemovesThemAndCollapsesSpaces()
    {
        const string text =
            "Sună la +40 722 123 456 sau 0722.123.456, mail ana.pop@gmail.com, insta @ana_p, https://x.ro/a www.olx.ro olx.ro/x";

        var cleaned = IllustrationPrompt.RemovePersonalData(text);

        cleaned.Should().Be("Sună la sau , mail , insta ,");
    }

    [Theory]
    [InlineData("scrie pe ana.pop@gmail.com azi", "scrie pe azi")]
    [InlineData("vezi https://x.ro/a azi", "vezi azi")]
    [InlineData("vezi www.olx.ro azi", "vezi azi")]
    [InlineData("vezi olx.ro/x azi", "vezi azi")]
    [InlineData("suna la 0722 123 456 azi", "suna la azi")]
    [InlineData("suna la +40 722 123 456 azi", "suna la azi")]
    [InlineData("suna la 0722.123.456 azi", "suna la azi")]
    [InlineData("suna la 0722-123-456 azi", "suna la azi")]
    [InlineData("insta @ana_p azi", "insta azi")]
    public void Given_OneKindOfPersonalData_When_RemovingPersonalData_Then_RemovesIt(string text, string expected)
    {
        var cleaned = IllustrationPrompt.RemovePersonalData(text);

        cleaned.Should().Be(expected);
    }

    [Theory]
    [InlineData("Laptop 8GB RAM")]
    [InlineData("Roti 26 inch")]
    [InlineData("Vând pisică")]
    public void Given_TextWithoutPersonalData_When_RemovingPersonalData_Then_StaysTheSame(string text)
    {
        var cleaned = IllustrationPrompt.RemovePersonalData(text);

        cleaned.Should().Be(text);
    }

    [Fact]
    public void Given_ManySpacesAroundText_When_RemovingPersonalData_Then_CollapsesAndTrims()
    {
        var cleaned = IllustrationPrompt.RemovePersonalData("  a   red    bike  ");

        cleaned.Should().Be("a red bike");
    }

    [Theory]
    [InlineData("a cat", "a cat")]
    [InlineData("  \"A red bike.\"  ", "A red bike")]
    [InlineData("a   red bike", "a red bike")]
    [InlineData("a cat ana@x.ro", "a cat")]
    public void Given_UsableAnswer_When_CleaningSubject_Then_ReturnsTheSubject(string answer, string expected)
    {
        var subject = IllustrationPrompt.CleanSubject(answer);

        subject.Should().Be(expected);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"...\"")]
    [InlineData("ana@x.ro")]
    [InlineData("a 24 inch monitor")]
    [InlineData("o pisică")]
    [InlineData("a cat\na dog")]
    [InlineData("a b c d e f g h j k l")]
    [InlineData("Sorry, I cannot help")]
    [InlineData("I can't do that")]
    [InlineData("unable to answer")]
    [InlineData("sorry buddy")]
    [InlineData("cannot continue")]
    [InlineData("can't stop now")]
    [InlineData("i agree with that")]
    [InlineData("i'm here right now")]
    public void Given_UnusableAnswer_When_CleaningSubject_Then_ReturnsNull(string? answer)
    {
        var subject = IllustrationPrompt.CleanSubject(answer);

        subject.Should().BeNull();
    }

    [Fact]
    public void Given_AnswerOfMaxLength_When_CleaningSubject_Then_ReturnsIt()
    {
        var answer = new string('a', IllustrationPrompt.MaxSubjectLength);

        var subject = IllustrationPrompt.CleanSubject(answer);

        subject.Should().Be(answer);
    }

    [Fact]
    public void Given_AnswerLongerThanMax_When_CleaningSubject_Then_ReturnsNull()
    {
        var answer = new string('a', IllustrationPrompt.MaxSubjectLength + 1);

        var subject = IllustrationPrompt.CleanSubject(answer);

        subject.Should().BeNull();
    }

    [Fact]
    public void Given_AnswerOfMaxWords_When_CleaningSubject_Then_ReturnsIt()
    {
        var subject = IllustrationPrompt.CleanSubject("a b c d e f g h j k");

        subject.Should().Be("a b c d e f g h j k");
    }
}

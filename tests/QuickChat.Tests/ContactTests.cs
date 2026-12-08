// Copyright (c) QuickChat contributors. Licensed under the MIT license.

using QuickChat.Contacts;
using Xunit;

namespace QuickChat.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("+91 98765 43210", "91", "919876543210")]
    [InlineData("+91-98765-43210", "", "919876543210")]
    [InlineData("98765 43210", "91", "919876543210")]
    [InlineData("098765 43210", "91", "919876543210")]
    [InlineData("0091 98765 43210", "91", "919876543210")]
    [InlineData("919876543210", "91", "919876543210")]
    [InlineData("(415) 555-0132", "1", "14155550132")]
    [InlineData("+1 415 555 0132 ext. 12", "91", "14155550132")]
    [InlineData("+44 7700 900123", "91", "447700900123")]
    [InlineData("९८७६५४३२१०", "91", "919876543210")]
    public void Normalizes(string raw, string cc, string expected)
    {
        Assert.Equal(expected, PhoneNumber.Normalize(raw, cc));
    }

    [Theory]
    [InlineData("")]
    [InlineData("12345")]
    [InlineData("call me")]
    [InlineData("+1234567890123456789")]
    public void RejectsNonNumbers(string raw)
    {
        Assert.Null(PhoneNumber.Normalize(raw, "91"));
    }

    [Theory]
    [InlineData("+91 98765 43210", true)]
    [InlineData("9876543", true)]
    [InlineData("98765", false)]
    [InlineData("rahul 98765 43210", false)]
    public void DetectsPhoneQueries(string q, bool expected) => Assert.Equal(expected, PhoneNumber.LooksLikePhoneNumber(q));
}

public class VCardTests
{
    [Fact]
    public void ReadsAndroidVCard21WithQuotedPrintableUnicode()
    {
        // Android exports non-ASCII names as quoted-printable UTF-8 with soft line breaks.
        const string vcf = "BEGIN:VCARD\r\nVERSION:2.1\r\nN;CHARSET=UTF-8;ENCODING=QUOTED-PRINTABLE:;=E0=A4=B0=E0=A4=BE=E0=A4=B9=E0=A5=81=E0=A4=B2;;;\r\n" +
            "FN;CHARSET=UTF-8;ENCODING=QUOTED-PRINTABLE:=E0=A4=B0=E0=A4=BE=E0=A4=B9=E0=A5=81=\r\n=E0=A4=B2\r\n" +
            "TEL;CELL:+91 98765 43210\r\nTEL;HOME:022 2345 6789\r\nEND:VCARD\r\n";

        var contacts = VCardParser.Parse(vcf, "91");

        var c = Assert.Single(contacts);
        Assert.Equal("राहुल", c.Name);
        Assert.Equal("919876543210", c.Primary.Digits);
        Assert.Equal("Mobile", c.Primary.Label);
        Assert.Equal(2, c.Numbers.Count);
    }

    [Fact]
    public void ReadsIPhoneVCard30WithGroupsAndFolding()
    {
        const string vcf = """
            BEGIN:VCARD
            VERSION:3.0
            N:Sharma;Priya;;;
            FN:Priya Sharma
            item1.TEL;type=pref:+1 (415) 555-0132
            TEL;type=CELL;type=VOICE;type=pref:+91 99887
             76655
            PHOTO;ENCODING=b;TYPE=JPEG:/9j/4AAQSkZJRgABAQAAAQABAAD
             /2wBDAAgGBgcGBQgHBwcJCQgKDBQNDAsLDBkSEw8UHR8eHR
            END:VCARD
            BEGIN:VCARD
            VERSION:3.0
            N:;;;;
            ORG:Dominos Pizza;
            TEL;type=WORK:1800 208 1234
            END:VCARD
            BEGIN:VCARD
            VERSION:3.0
            FN:No Phone Person
            EMAIL:a@b.c
            END:VCARD
            """;

        var contacts = VCardParser.Parse(vcf, "91");

        Assert.Equal(2, contacts.Count);
        Assert.Equal("Priya Sharma", contacts[0].Name);
        Assert.Equal("919988776655", contacts[0].Primary.Digits); // mobile first
        Assert.Equal("14155550132", contacts[0].Numbers[1].Digits);
        Assert.Equal("Dominos Pizza", contacts[1].Name);
    }

    [Fact]
    public void BuildsNameFromStructuredNameWhenFnMissing()
    {
        const string vcf = "BEGIN:VCARD\nVERSION:4.0\nN:Kumar;Amit;R.;Dr.;\nTEL;VALUE=uri;TYPE=cell:tel:+91-90000-11111\nEND:VCARD\n";
        var c = Assert.Single(VCardParser.Parse(vcf, "91"));
        Assert.Equal("Dr. Amit R. Kumar", c.Name);
        Assert.Equal("919000011111", c.Primary.Digits);
    }

    [Fact]
    public void UnescapesValues()
    {
        const string vcf = "BEGIN:VCARD\nVERSION:3.0\nFN:Mehta\\, Rohan\nN:Mehta\\;Jr;Rohan;;;\nTEL:9876543210\nEND:VCARD\n";
        var c = Assert.Single(VCardParser.Parse(vcf, "91"));
        Assert.Equal("Mehta, Rohan", c.Name);
    }
}

public class CsvTests
{
    [Fact]
    public void ReadsNewGoogleContactsExport()
    {
        const string csv = "First Name,Middle Name,Last Name,Nickname,Organization Name,Phone 1 - Label,Phone 1 - Value,Phone 2 - Label,Phone 2 - Value\n" +
            "Ankit,,Verma,,,* Mobile,+91 91234 56789 ::: +91 98765 00000,Work,022 4000 1234\n" +
            ",,,,\"Acme, Inc.\",Work,+91 80 4000 5000,,\n" +
            "Empty,,Person,,,,,,\n";

        var contacts = CsvContactParser.Parse(csv, "91");

        Assert.Equal(2, contacts.Count);
        Assert.Equal("Ankit Verma", contacts[0].Name);
        Assert.Equal(["919123456789", "919876500000", "912240001234"], contacts[0].Numbers.Select(n => n.Digits));
        Assert.Equal("Mobile", contacts[0].Primary.Label);
        Assert.Equal("Acme, Inc.", contacts[1].Name);
    }

    [Fact]
    public void ReadsOldGoogleExportWithTypeColumns()
    {
        const string csv = "Name,Given Name,Family Name,Phone 1 - Type,Phone 1 - Value\r\n\"Neha Gupta\",Neha,Gupta,Mobile,98111 22233\r\n";
        var c = Assert.Single(CsvContactParser.Parse(csv, "91"));
        Assert.Equal("Neha Gupta", c.Name);
        Assert.Equal("919811122233", c.Primary.Digits);
    }

    [Fact]
    public void ReadsOutlookExport()
    {
        const string csv = "First Name,Last Name,Business Phone,Home Phone,Mobile Phone,Business Fax\n" +
            "Sam,Lee,+1 206 555 0100,,+1 206 555 0199,+1 206 555 0111\n";
        var c = Assert.Single(CsvContactParser.Parse(csv, "1"));
        Assert.Equal("Sam Lee", c.Name);
        Assert.Equal("12065550199", c.Primary.Digits); // mobile first
        Assert.Equal(2, c.Numbers.Count); // fax ignored
    }

    [Fact]
    public void ReadsSimpleSemicolonSheet()
    {
        const string csv = "Name;WhatsApp\nMom;9876543210\n\"Dad \"\"Papa\"\"\";9876500001\n";
        var contacts = CsvContactParser.Parse(csv, "91");
        Assert.Equal(["Mom", "Dad \"Papa\""], contacts.Select(c => c.Name));
    }
}

public class SearchTests
{
    private static readonly List<Contact> People =
    [
        Make("Rahul Kumar", "919000000001"),
        Make("Rahul", "919000000002"),
        Make("Kumar Sanu", "919000000003"),
        Make("Priya Rahulkar", "919000000004"),
        Make("José Álvarez", "34600000005"),
        Make("राहुल शर्मा", "919000000006"),
    ];

    private static Contact Make(string name, string digits) => new(name, [new ContactNumber("+" + digits, digits, "Mobile")]);

    private static string[] Names(string q, int max = 10) => ContactSearch.Search(People, q, max).Select(c => c.Name).ToArray();

    [Fact]
    public void ExactAndPrefixMatchesComeFirst()
    {
        Assert.Equal(["Rahul", "Rahul Kumar", "Priya Rahulkar"], Names("rahul"));
    }

    [Fact]
    public void MatchesAnyWordStart() => Assert.Equal(["Kumar Sanu", "Rahul Kumar"], Names("kum"));

    [Fact]
    public void MatchesSeveralWordPrefixes() => Assert.Equal(["Rahul Kumar"], Names("ra ku"));

    [Fact]
    public void MatchesInitials() => Assert.Equal(["Kumar Sanu", "Rahul Kumar"], Names("ks").Concat(Names("rk")).ToArray());

    [Fact]
    public void IgnoresAccents() => Assert.Equal(["José Álvarez"], Names("jose alv"));

    [Fact]
    public void MatchesDevanagari() => Assert.Equal(["राहुल शर्मा"], Names("राहुल"));

    [Fact]
    public void MatchesNumberDigits() => Assert.Equal(["Kumar Sanu"], Names("0000003"));

    [Fact]
    public void RespectsLimit() => Assert.Single(Names("rahul", 1));

    [Fact]
    public void EmptyQueryReturnsNothing() => Assert.Empty(Names("  "));
}

public class StoreTests
{
    [Fact]
    public void LoadsFolderAndReloadsWhenFileChanges()
    {
        var dir = Directory.CreateTempSubdirectory("quickchat-test").FullName;
        try
        {
            File.WriteAllText(Path.Combine(dir, "phone.vcf"), "BEGIN:VCARD\nFN:Asha\nTEL;CELL:9876543210\nEND:VCARD\n");
            File.WriteAllText(Path.Combine(dir, "google.csv"), "Name,Phone 1 - Value\nAsha,+91 98765 43210\nBob,+91 90000 00000\n");
            File.WriteAllText(Path.Combine(dir, "notes.txt"), "ignored");

            var store = new ContactStore(() => [dir, Path.Combine(dir, "missing.vcf")], () => "91");

            Assert.Equal(["Asha", "Bob"], store.Contacts.Select(c => c.Name)); // Asha de-duplicated
            Assert.Contains("missing.vcf", store.LastError);
            Assert.Equal(2, store.LoadedFiles.Count);

            File.WriteAllText(Path.Combine(dir, "phone.vcf"), "BEGIN:VCARD\nFN:Chitra\nTEL;CELL:9876543219\nEND:VCARD\n");
            store.Invalidate();
            Assert.Equal(["Asha", "Bob", "Chitra"], store.Contacts.Select(c => c.Name));
            Assert.Equal("Chitra", store.Search("chi", 3).Single().Name);
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }
}

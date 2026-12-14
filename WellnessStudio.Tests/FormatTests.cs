namespace WellnessStudio.Tests;

public class FormatTests
{
    [Fact]
    public void Phone_is_grouped()
    {
        Assert.Equal("0532 123 45 67", Format.Phone("05321234567"));
    }

    [Fact]
    public void Money_uses_turkish_lira()
    {
        Assert.Equal("₺3.500", Format.Money(3500m));
    }

    [Theory]
    [InlineData("Deniz Kurt", "DK")]
    [InlineData("İpek Erdoğan", "İE")]
    [InlineData("Selin", "S")]
    public void Initials_take_first_and_last_name(string name, string expected)
    {
        Assert.Equal(expected, Format.Initials(name));
    }

    [Theory]
    [InlineData("İpek Erdoğan", "ipek")]
    [InlineData("Elif Şahin", "ŞAHİN")]
    [InlineData("Işıl Kaya", "ışıl")]
    public void Search_follows_turkish_letters(string text, string search)
    {
        Assert.True(Format.ContainsIgnoreCase(text, search));
    }

    [Fact]
    public void Age_counts_birthday()
    {
        Assert.Equal(36, Format.Age(new DateOnly(1990, 12, 12), TestData.Today));   // doğum günü bugün
        Assert.Equal(36, Format.Age(new DateOnly(1990, 12, 13), TestData.Today.AddDays(1)));
        Assert.Equal(35, Format.Age(new DateOnly(1990, 12, 13), TestData.Today));   // doğum günü yarın
    }
}

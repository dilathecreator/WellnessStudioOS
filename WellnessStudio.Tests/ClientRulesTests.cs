namespace WellnessStudio.Tests;

public class ClientRulesTests
{
    [Theory]
    [InlineData("0532 123 45 67", "05321234567")]
    [InlineData("+90 532 123 45 67", "05321234567")]
    [InlineData("532-123-4567", "05321234567")]
    [InlineData("(0532) 1234567", "05321234567")]
    [InlineData("0212 123 45 67", null)]   // sabit hat değil, cep telefonu olmalı
    [InlineData("12345", null)]
    [InlineData("", null)]
    public void NormalizePhone_accepts_common_formats(string input, string? expected)
    {
        Assert.Equal(expected, ClientRules.NormalizePhone(input));
    }

    [Fact]
    public void Valid_form_has_no_errors()
    {
        var errors = ClientRules.Validate("Ada", "Lovelace", "05321234567", "ada@ornek.com", new DateOnly(1990, 1, 1), TestData.Today);
        Assert.Empty(errors);
    }

    [Fact]
    public void Empty_form_lists_every_problem()
    {
        var errors = ClientRules.Validate(" ", "", "abc", "yanlis-eposta", TestData.Today.AddDays(1), TestData.Today);
        Assert.Equal(5, errors.Count);
    }

    [Fact]
    public void Phone_used_by_another_client_is_detected()
    {
        var data = new StudioData();
        data.Clients.Add(new Client { Id = 1, FirstName = "A", Phone = "05321234567" });

        Assert.True(ClientRules.IsPhoneUsed(data, "05321234567", exceptClientId: 2));
        Assert.False(ClientRules.IsPhoneUsed(data, "05321234567", exceptClientId: 1));   // kendisi
    }
}

using System.Xml.Linq;
using FluentAssertions;
using KSeF.Backend.Models.Requests;
using KSeF.Backend.Services.Invoice;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace KSeF_Backend.Tests.Services;

public class InvoiceXmlGeneratorTests
{
    private readonly InvoiceXmlGenerator _sut =
        new(NullLogger<InvoiceXmlGenerator>.Instance);

    [Fact]
    public void Generate_includes_discount_and_uses_discounted_totals()
    {
        var request = ValidInvoice([
            new InvoiceItem
            {
                Name = "Usługa",
                Unit = "szt.",
                Quantity = 2m,
                UnitPriceNet = 50m,
                DiscountPercent = 20m,
                VatRate = "23"
            }
        ]);

        var document = XDocument.Parse(_sut.Generate(request));

        Value(document, "P_10").Should().Be("20.00");
        Value(document, "P_11").Should().Be("80.00");
        Value(document, "P_13_1").Should().Be("80.00");
        Value(document, "P_14_1").Should().Be("18.40");
        Value(document, "P_15").Should().Be("98.40");
    }

    [Fact]
    public void Generate_sums_vat_rounded_for_each_line_like_the_frontend()
    {
        var items = Enumerable.Range(1, 3)
            .Select(index => new InvoiceItem
            {
                Name = $"Pozycja {index}",
                Unit = "szt.",
                Quantity = 1m,
                UnitPriceNet = 0.03m,
                VatRate = "23"
            })
            .ToList();

        var document = XDocument.Parse(_sut.Generate(ValidInvoice(items)));

        Value(document, "P_13_1").Should().Be("0.09");
        Value(document, "P_14_1").Should().Be("0.03");
        Value(document, "P_15").Should().Be("0.12");
    }

    [Fact]
    public void Generate_reports_rates_from_one_band_in_a_single_summary_field()
    {
        var document = XDocument.Parse(_sut.Generate(ValidInvoice([
            Item(100m, "23"),
            Item(100m, "22"),
            Item(50m, "np II")
        ])));

        var names = document.Descendants().Select(element => element.Name.LocalName).ToList();
        names.Should().ContainSingle(name => name == "P_13_1");
        names.Should().ContainSingle(name => name == "P_14_1");
        Value(document, "P_13_1").Should().Be("200.00");
        Value(document, "P_14_1").Should().Be("45.00");
        Value(document, "P_13_9").Should().Be("50.00");
        Value(document, "P_15").Should().Be("295.00");
    }

    [Theory]
    [InlineData("0", "0 KR")]
    [InlineData("np", "np I")]
    [InlineData("NP II", "np II")]
    [InlineData("ZW", "zw")]
    [InlineData("23", "23")]
    public void Generate_uses_rate_codes_from_the_fa3_schema(string vatRate, string expected)
    {
        var document = XDocument.Parse(_sut.Generate(ValidInvoice([Item(10m, vatRate)])));

        Value(document, "P_12").Should().Be(expected);
    }

    [Theory]
    [InlineData("4", "P_13_4")]
    [InlineData("np II", "P_13_9")]
    [InlineData("oo", "P_13_10")]
    public void Generate_reports_special_rates_in_their_summary_fields(string vatRate, string summaryField)
    {
        var document = XDocument.Parse(_sut.Generate(ValidInvoice([Item(10m, vatRate)])));

        Value(document, summaryField).Should().Be("10.00");
    }

    [Theory]
    [InlineData("oo", "1")]
    [InlineData("np II", "1")]
    [InlineData("23", "2")]
    public void Generate_marks_reverse_charge(string vatRate, string expected)
    {
        var document = XDocument.Parse(_sut.Generate(ValidInvoice([Item(10m, vatRate)])));

        Value(document, "P_18").Should().Be(expected);
    }

    [Fact]
    public void Generate_states_the_legal_basis_of_a_vat_exemption()
    {
        var request = ValidInvoice([Item(10m, "zw")]);
        request.VatExemptionReason = "art. 113 ust. 1 ustawy o VAT";

        var document = XDocument.Parse(_sut.Generate(request));

        Value(document, "P_19").Should().Be("1");
        Value(document, "P_19A").Should().Be("art. 113 ust. 1 ustawy o VAT");
        Value(document, "P_19N").Should().BeNull();
    }

    [Fact]
    public void Generate_converts_vat_to_pln_for_a_foreign_currency()
    {
        var request = ValidInvoice([Item(100m, "23")]);
        request.Currency = "EUR";
        request.ExchangeRate = 4.2567m;

        var document = XDocument.Parse(_sut.Generate(request));

        Value(document, "P_14_1").Should().Be("23.00");
        Value(document, "P_14_1W").Should().Be("97.90");
        Value(document, "KursWaluty").Should().Be("4.2567");
    }

    [Fact]
    public void Generate_writes_the_bank_account_without_spaces()
    {
        var request = ValidInvoice([Item(1m, "23")]);
        request.Payment = new PaymentData { BankAccount = "PL11 2222 3333 4444 5555 6666 7777" };

        Value(XDocument.Parse(_sut.Generate(request)), "NrRB").Should().Be("PL11222233334444555566667777");
    }

    [Fact]
    public void Generate_escapes_every_user_supplied_value()
    {
        const string text = "1</X><Y>&\"";
        var request = ValidInvoice([Item(1m, "23")]);
        request.Payment = new PaymentData { DueDate = text, BankAccount = text, Paid = true, PaidDate = text };
        request.CorrectionData = new CorrectionData
        {
            OriginalInvoiceNumber = text,
            OriginalIssueDate = text,
            OriginalKsefNumber = text,
            Reason = text
        };

        var document = XDocument.Parse(_sut.Generate(request));

        foreach (var name in new[]
                 {
                     "Termin", "NrRB", "DataZaplaty", "NrFaKorygowanej",
                     "DataWystFaKorygowanej", "NrKSeFFaKorygowanej", "PrzyczynaKorekty"
                 })
        {
            Value(document, name).Should().Be(text);
        }
    }

    private static InvoiceItem Item(decimal unitPriceNet, string vatRate) => new()
    {
        Name = "Usługa",
        Unit = "szt.",
        Quantity = 1m,
        UnitPriceNet = unitPriceNet,
        VatRate = vatRate
    };

    private static string? Value(XDocument document, string localName) =>
        document.Descendants().FirstOrDefault(element => element.Name.LocalName == localName)?.Value;

    private static CreateInvoiceRequest ValidInvoice(List<InvoiceItem> items) => new()
    {
        InvoiceNumber = "FV/2026/1",
        IssueDate = "2026-07-13",
        SaleDate = "2026-07-13",
        Seller = new PartyData
        {
            Nip = "5260001228",
            Name = "Sprzedawca",
            AddressLine1 = "ul. Testowa 1"
        },
        Buyer = new PartyData
        {
            Nip = "5250001009",
            Name = "Nabywca",
            AddressLine1 = "ul. Przykładowa 2"
        },
        Items = items
    };
}

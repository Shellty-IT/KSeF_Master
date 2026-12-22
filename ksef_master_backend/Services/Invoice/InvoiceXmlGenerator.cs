using System.Globalization;
using System.Text;
using System.Xml.Linq;
using KSeF.Backend.Infrastructure;
using KSeF.Backend.Models.Requests;

namespace KSeF.Backend.Services.Invoice;

public class InvoiceXmlGenerator
{
    private const string DomesticCurrency = "PLN";
    private const string ExemptRate = "zw";
    private static readonly string[] ReverseChargeRates = ["oo", "np ii"];

    private static readonly XNamespace Ns = "http://crd.gov.pl/wzor/2025/06/25/13775/";

    private static readonly VatSummaryField[] VatSummaryFields =
    [
        new("P_13_1", "P_14_1", ["23", "22"]),
        new("P_13_2", "P_14_2", ["8", "7"]),
        new("P_13_3", "P_14_3", ["5"]),
        new("P_13_4", "P_14_4", ["4", "3"]),
        new("P_13_6_1", null, ["0"]),
        new("P_13_7", null, [ExemptRate]),
        new("P_13_8", null, ["np", "np i"]),
        new("P_13_9", null, ["np ii"]),
        new("P_13_10", null, ["oo"])
    ];

    private readonly ILogger<InvoiceXmlGenerator> _logger;

    public InvoiceXmlGenerator(ILogger<InvoiceXmlGenerator> logger)
    {
        _logger = logger;
    }

    public string Generate(CreateInvoiceRequest invoice)
    {
        _logger.LogInformation("Generowanie XML faktury: {Number}", invoice.InvoiceNumber);

        var root = new XElement(Ns + "Faktura",
            BuildHeader(),
            BuildSeller(invoice.Seller),
            BuildBuyer(invoice.Buyer),
            BuildInvoiceBody(invoice));

        return new StringBuilder()
            .AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>")
            .AppendLine(root.ToString())
            .ToString();
    }

    private static XElement BuildHeader() =>
        new(Ns + "Naglowek",
            new XElement(Ns + "KodFormularza",
                new XAttribute("kodSystemowy", "FA (3)"),
                new XAttribute("wersjaSchemy", "1-0E"),
                "FA"),
            Element("WariantFormularza", "3"),
            Element("DataWytworzeniaFa", DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ")),
            Element("SystemInfo", "KSeF Master v1.0"));

    private static XElement BuildSeller(PartyData seller) =>
        new(Ns + "Podmiot1",
            BuildIdentity(seller),
            BuildAddress(seller));

    private static XElement BuildBuyer(PartyData buyer) =>
        new(Ns + "Podmiot2",
            BuildIdentity(buyer),
            string.IsNullOrWhiteSpace(buyer.AddressLine1) ? null : BuildAddress(buyer),
            // FA(3) — JST i GV są wymagane w Podmiot2
            Element("JST", "2"),
            Element("GV", "2"));

    private static XElement BuildIdentity(PartyData party) =>
        new(Ns + "DaneIdentyfikacyjne",
            Element("NIP", party.Nip),
            Element("Nazwa", party.Name));

    private static XElement BuildAddress(PartyData party) =>
        new(Ns + "Adres",
            Element("KodKraju", party.CountryCode),
            Element("AdresL1", party.AddressLine1),
            OptionalElement("AdresL2", party.AddressLine2));

    private static XElement BuildInvoiceBody(CreateInvoiceRequest invoice)
    {
        var currency = string.IsNullOrWhiteSpace(invoice.Currency) ? DomesticCurrency : invoice.Currency;
        var exchangeRate = currency == DomesticCurrency ? null : invoice.ExchangeRate;

        return new XElement(Ns + "Fa",
            Element("KodWaluty", currency),
            Element("P_1", invoice.IssueDate),
            OptionalElement("P_1M", invoice.IssuePlace),
            Element("P_2", invoice.InvoiceNumber),
            OptionalElement("P_6", invoice.SaleDate),
            BuildVatSummary(invoice.Items, exchangeRate),
            Element("P_15", FormatMoney(invoice.Items.Sum(item => CalculateLineNet(item) + CalculateLineVat(item)))),
            BuildAnnotations(invoice),
            Element("RodzajFaktury", invoice.CorrectionData is null ? "VAT" : "KOR"),
            invoice.CorrectionData is null ? null : BuildCorrection(invoice.CorrectionData),
            invoice.Items.Select((item, index) => BuildLine(item, index, exchangeRate)),
            invoice.Payment is null ? null : BuildPayment(invoice.Payment));
    }

    private static IEnumerable<XElement> BuildVatSummary(List<InvoiceItem> items, decimal? exchangeRate)
    {
        foreach (var field in VatSummaryFields)
        {
            var taxedItems = items
                .Where(item => field.Rates.Contains(NormalizeRate(item.VatRate)))
                .ToList();
            if (taxedItems.Count == 0)
                continue;

            yield return Element(field.NetElement, FormatMoney(taxedItems.Sum(CalculateLineNet)));
            if (field.VatElement is null)
                continue;

            var vat = taxedItems.Sum(CalculateLineVat);
            yield return Element(field.VatElement, FormatMoney(vat));
            if (exchangeRate is not null)
                yield return Element($"{field.VatElement}W", FormatMoney(RoundMoney(vat * exchangeRate.Value)));
        }
    }

    private static XElement BuildAnnotations(CreateInvoiceRequest invoice) =>
        new(Ns + "Adnotacje",
            Element("P_16", "2"),
            Element("P_17", "2"),
            Element("P_18", ReverseChargeRates.Any(rate => HasRate(invoice, rate)) ? "1" : "2"),
            Element("P_18A", "2"),
            new XElement(Ns + "Zwolnienie", HasRate(invoice, ExemptRate)
                ? [Element("P_19", "1"), Element("P_19A", invoice.VatExemptionReason)]
                : [Element("P_19N", "1")]),
            new XElement(Ns + "NoweSrodkiTransportu", Element("P_22N", "1")),
            Element("P_23", "2"),
            new XElement(Ns + "PMarzy", Element("P_PMarzyN", "1")));

    private static IEnumerable<XElement?> BuildCorrection(CorrectionData correction)
    {
        yield return OptionalElement("PrzyczynaKorekty", correction.Reason);
        yield return OptionalElement("TypKorekty", correction.CorrectionType?.ToString(CultureInfo.InvariantCulture));

        var hasKsefNumber = !string.IsNullOrWhiteSpace(correction.OriginalKsefNumber);
        yield return new XElement(Ns + "DaneFaKorygowanej",
            Element("DataWystFaKorygowanej", correction.OriginalIssueDate),
            Element("NrFaKorygowanej", correction.OriginalInvoiceNumber),
            Element(hasKsefNumber ? "NrKSeF" : "NrKSeFN", "1"),
            OptionalElement("NrKSeFFaKorygowanej", correction.OriginalKsefNumber));
    }

    private static XElement BuildLine(InvoiceItem item, int index, decimal? exchangeRate)
    {
        var net = CalculateLineNet(item);
        var discountAmount = RoundMoney(item.Quantity * item.UnitPriceNet) - net;

        return new XElement(Ns + "FaWiersz",
            Element("NrWierszaFa", (index + 1).ToString(CultureInfo.InvariantCulture)),
            Element("P_7", item.Name),
            Element("P_8A", item.Unit),
            Element("P_8B", FormatQuantity(item.Quantity)),
            Element("P_9A", FormatUnitPrice(item.UnitPriceNet)),
            discountAmount > 0 ? Element("P_10", FormatMoney(discountAmount)) : null,
            Element("P_11", FormatMoney(net)),
            Element("P_12", MapVatRate(item.VatRate)),
            exchangeRate is null ? null : Element("KursWaluty", FormatQuantity(exchangeRate.Value)));
    }

    private static XElement BuildPayment(PaymentData payment)
    {
        var method = payment.Method?.ToLowerInvariant() switch
        {
            "gotówka" or "gotowka" or "cash" => "1",
            "karta" or "card" => "2",
            "przelew" or "transfer" => "6",
            _ => null
        };

        return new XElement(Ns + "Platnosc",
            payment.Paid == true ? Element("Zaplacono", "1") : null,
            payment.Paid == true ? OptionalElement("DataZaplaty", payment.PaidDate) : null,
            OptionalSection("TerminPlatnosci", "Termin", payment.DueDate),
            OptionalElement("FormaPlatnosci", method),
            OptionalSection("RachunekBankowy", "NrRB", FieldFormats.RemoveWhitespace(payment.BankAccount)));
    }

    private static decimal CalculateLineNet(InvoiceItem item)
    {
        var discount = Math.Clamp(item.DiscountPercent, 0m, 100m);
        return RoundMoney(item.Quantity * item.UnitPriceNet * (1m - discount / 100m));
    }

    private static decimal CalculateLineVat(InvoiceItem item)
    {
        var isNumericRate = decimal.TryParse(
            item.VatRate, NumberStyles.Any, CultureInfo.InvariantCulture, out var rate);

        return isNumericRate ? RoundMoney(CalculateLineNet(item) * rate / 100m) : 0m;
    }

    private static bool HasRate(CreateInvoiceRequest invoice, string rate) =>
        invoice.Items.Any(item => NormalizeRate(item.VatRate) == rate);

    private static string NormalizeRate(string vatRate) => vatRate.Trim().ToLowerInvariant();

    private static string MapVatRate(string vatRate) => NormalizeRate(vatRate) switch
    {
        "0" => "0 KR",
        "np" or "np i" => "np I",
        "np ii" => "np II",
        var rate => rate
    };

    private static decimal RoundMoney(decimal value) =>
        Math.Round(value, 2, MidpointRounding.AwayFromZero);

    private static string FormatMoney(decimal value) =>
        value.ToString("F2", CultureInfo.InvariantCulture);

    private static string FormatQuantity(decimal value) =>
        value.ToString("0.0#####", CultureInfo.InvariantCulture);

    private static string FormatUnitPrice(decimal value)
    {
        var formatted = value.ToString("0.########", CultureInfo.InvariantCulture);
        return formatted.Contains('.') ? formatted : $"{formatted}.00";
    }

    private static XElement Element(string name, string? value) => new(Ns + name, value ?? string.Empty);

    private static XElement? OptionalElement(string name, string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : Element(name, value);

    private static XElement? OptionalSection(string sectionName, string elementName, string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : new XElement(Ns + sectionName, Element(elementName, value));

    private sealed record VatSummaryField(string NetElement, string? VatElement, string[] Rates);
}

using FluentValidation;
using KSeF.Backend.Infrastructure;
using KSeF.Backend.Models.Requests;

namespace KSeF.Backend.Validators;

public class CreateInvoiceRequestValidator : AbstractValidator<CreateInvoiceRequest>
{
    private const int TextMaxLength = 256;
    private const int LongTextMaxLength = 512;

    public CreateInvoiceRequestValidator()
    {
        KSeFText(RuleFor(x => x.InvoiceNumber)
            .NotEmpty().WithMessage("Numer faktury jest wymagany"), "Numer faktury", TextMaxLength);

        KSeFText(RuleFor(x => x.IssuePlace), "Miejsce wystawienia", TextMaxLength);

        RuleFor(x => x.IssueDate)
            .NotEmpty().WithMessage("Data wystawienia jest wymagana")
            .Must(FieldFormats.IsIsoDate).WithMessage("Data wystawienia musi być w formacie RRRR-MM-DD");

        RuleFor(x => x.SaleDate)
            .NotEmpty().WithMessage("Data sprzedaży jest wymagana")
            .Must(FieldFormats.IsIsoDate).WithMessage("Data sprzedaży musi być w formacie RRRR-MM-DD");

        RuleFor(x => x.Currency)
            .NotEmpty().WithMessage("Waluta jest wymagana")
            .Matches(@"^[A-Z]{3}$").WithMessage("Waluta musi być trzyznakowym kodem ISO zapisanym wielkimi literami");

        RuleFor(x => x.ExchangeRate)
            .NotNull().WithMessage("Dla waluty innej niż PLN wymagany jest kurs waluty")
            .GreaterThan(0).WithMessage("Kurs waluty musi być większy od 0")
            .When(x => x.Currency != "PLN");

        KSeFText(RuleFor(x => x.VatExemptionReason)
            .NotEmpty().WithMessage("Dla stawki ZW wymagana jest podstawa prawna zwolnienia z VAT")
            .When(HasExemptItem, ApplyConditionTo.CurrentValidator), "Podstawa zwolnienia z VAT", TextMaxLength);

        RuleFor(x => x.Seller)
            .NotNull().WithMessage("Dane sprzedawcy są wymagane");

        When(x => x.Seller != null, () =>
        {
            RuleFor(x => x.Seller!.Nip)
                .NotEmpty().WithMessage("NIP sprzedawcy jest wymagany")
                .Matches(@"^\d{10}$").WithMessage("NIP sprzedawcy musi składać się z 10 cyfr");

            KSeFText(RuleFor(x => x.Seller!.Name)
                .NotEmpty().WithMessage("Nazwa sprzedawcy jest wymagana"), "Nazwa sprzedawcy", LongTextMaxLength);

            KSeFText(RuleFor(x => x.Seller!.AddressLine1)
                .NotEmpty().WithMessage("Adres sprzedawcy jest wymagany"), "Adres sprzedawcy", LongTextMaxLength);

            KSeFText(RuleFor(x => x.Seller!.AddressLine2), "Adres sprzedawcy", LongTextMaxLength);

            RuleFor(x => x.Seller!.CountryCode)
                .Matches(@"^[A-Z]{2}$").WithMessage("Kod kraju sprzedawcy musi mieć format ISO alfa-2");
        });

        RuleFor(x => x.Buyer)
            .NotNull().WithMessage("Dane nabywcy są wymagane");

        When(x => x.Buyer != null, () =>
        {
            RuleFor(x => x.Buyer!.Nip)
                .NotEmpty().WithMessage("NIP nabywcy jest wymagany")
                .Matches(@"^\d{10}$").WithMessage("NIP nabywcy musi składać się z 10 cyfr");

            KSeFText(RuleFor(x => x.Buyer!.Name)
                .NotEmpty().WithMessage("Nazwa nabywcy jest wymagana"), "Nazwa nabywcy", LongTextMaxLength);

            KSeFText(RuleFor(x => x.Buyer!.AddressLine1)
                .NotEmpty().WithMessage("Adres nabywcy jest wymagany"), "Adres nabywcy", LongTextMaxLength);

            KSeFText(RuleFor(x => x.Buyer!.AddressLine2), "Adres nabywcy", LongTextMaxLength);

            RuleFor(x => x.Buyer!.CountryCode)
                .Matches(@"^[A-Z]{2}$").WithMessage("Kod kraju nabywcy musi mieć format ISO alfa-2");
        });

        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Faktura musi zawierać przynajmniej jedną pozycję");

        RuleForEach(x => x.Items).ChildRules(item =>
        {
            KSeFText(item.RuleFor(x => x.Name)
                .NotEmpty().WithMessage("Nazwa pozycji jest wymagana"), "Nazwa pozycji", LongTextMaxLength);

            KSeFText(item.RuleFor(x => x.Unit)
                .NotEmpty().WithMessage("Jednostka miary jest wymagana"), "Jednostka miary", TextMaxLength);

            item.RuleFor(x => x.Quantity)
                .GreaterThan(0).WithMessage("Ilość musi być większa od 0");

            item.RuleFor(x => x.UnitPriceNet)
                .GreaterThanOrEqualTo(0).WithMessage("Cena nie może być ujemna");

            item.RuleFor(x => x.DiscountPercent)
                .InclusiveBetween(0, 100).WithMessage("Rabat musi mieścić się w zakresie od 0 do 100%");

            item.RuleFor(x => x.VatRate)
                .Must(IsSupportedVatRate).WithMessage("Nieobsługiwana stawka VAT");
        });

        When(x => x.Payment != null, () =>
        {
            RuleFor(x => x.Payment!.DueDate)
                .Must(FieldFormats.IsIsoDate).WithMessage("Nieprawidłowy termin płatności")
                .When(x => !string.IsNullOrWhiteSpace(x.Payment!.DueDate));

            RuleFor(x => x.Payment!.PaidDate)
                .Must(FieldFormats.IsIsoDate).WithMessage("Dla faktury opłaconej wymagana jest data zapłaty")
                .When(x => x.Payment!.Paid == true);

            RuleFor(x => x.Payment!.BankAccount)
                .Must(account => FieldFormats.RemoveWhitespace(account).Length is >= 10 and <= 34)
                .WithMessage("Numer rachunku musi mieć od 10 do 34 znaków")
                .When(x => !string.IsNullOrWhiteSpace(x.Payment!.BankAccount));
        });
    }

    private static void KSeFText<T>(IRuleBuilder<T, string?> rule, string fieldName, int maxLength) =>
        rule
            .MaximumLength(maxLength).WithMessage($"{fieldName} może mieć maksymalnie {maxLength} znaków")
            .Must(FieldFormats.IsKSeFText).WithMessage($"{fieldName} zawiera znaki niedozwolone w KSeF");

    private static bool HasExemptItem(CreateInvoiceRequest request) =>
        request.Items?.Any(item => string.Equals(item.VatRate?.Trim(), "zw", StringComparison.OrdinalIgnoreCase)) == true;

    private static bool IsSupportedVatRate(string? value) =>
        !string.IsNullOrWhiteSpace(value) && value.Trim().ToLowerInvariant() is
            "23" or "22" or "8" or "7" or "5" or "4" or "3" or "0" or "zw" or "oo" or "np" or "np i" or "np ii";
}

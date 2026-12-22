using FluentValidation;
using KSeF.Backend.Models.Constants;
using KSeF.Backend.Models.Data;
using KSeF.Backend.Models.Requests;

namespace KSeF.Backend.Validators;

public class CompanySetupRequestValidator : AbstractValidator<CompanySetupRequest>
{
    public CompanySetupRequestValidator()
    {
        RuleFor(x => x.CompanyName)
            .NotEmpty().WithMessage("Nazwa firmy jest wymagana")
            .MaximumLength(CompanyProfile.CompanyNameMaxLength)
            .WithMessage($"Nazwa firmy nie może przekraczać {CompanyProfile.CompanyNameMaxLength} znaków");

        RuleFor(x => x.Nip)
            .NotEmpty().WithMessage("NIP jest wymagany")
            .Length(10).WithMessage("NIP musi mieć dokładnie 10 znaków")
            .Matches(@"^\d{10}$").WithMessage("NIP musi składać się z 10 cyfr");

        RuleFor(x => x.KsefToken)
            .NotEmpty().WithMessage("Token KSeF jest wymagany")
            .Must(t => t.Contains('|')).WithMessage("Nieprawidłowy format tokenu KSeF");

        RuleFor(x => x.KsefEnvironment)
            .NotEmpty().WithMessage("Środowisko KSeF jest wymagane")
            .Must(KSeFConstants.Environments.IsSupported)
            .WithMessage("Dozwolone środowiska: 'Test' lub 'Production'");
    }
}
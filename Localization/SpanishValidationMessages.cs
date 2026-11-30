using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace G3AspNet.Localization;

/// <summary>
/// Mensajes de validación en español para los formularios. Solo actúa sobre los atributos
/// sin <c>ErrorMessage</c>: un mensaje escrito en el modelo tiene prioridad.
/// </summary>
public sealed class SpanishValidationMessages : IValidationMetadataProvider
{
    // Estos atributos devuelven su texto en inglés en ErrorMessage aunque no se haya escrito ninguno.
    private static readonly HashSet<string?> BuiltInMessages = new ValidationAttribute[]
    {
        new EmailAddressAttribute(), new PhoneAttribute(), new UrlAttribute(),
        new CreditCardAttribute(), new FileExtensionsAttribute()
    }.Select(attribute => attribute.ErrorMessage).ToHashSet();

    /// <summary>Registra estos mensajes y los de conversión de valores (números, fechas, listas...).</summary>
    public static void Configure(MvcOptions options)
    {
        options.ModelMetadataDetailsProviders.Add(new SpanishValidationMessages());

        var messages = options.ModelBindingMessageProvider;
        messages.SetAttemptedValueIsInvalidAccessor((value, field) => $"El valor «{value}» no es válido para {field}.");
        messages.SetNonPropertyAttemptedValueIsInvalidAccessor(value => $"El valor «{value}» no es válido.");
        messages.SetUnknownValueIsInvalidAccessor(field => $"El valor indicado para {field} no es válido.");
        messages.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor indicado no es válido.");
        messages.SetValueIsInvalidAccessor(value => $"El valor «{value}» no es válido.");
        messages.SetValueMustNotBeNullAccessor(_ => "Este campo es obligatorio.");
        messages.SetValueMustBeANumberAccessor(field => $"El campo {field} debe ser un número.");
        messages.SetNonPropertyValueMustBeANumberAccessor(() => "El valor debe ser un número.");
        messages.SetMissingBindRequiredValueAccessor(field => $"Falta el valor del campo {field}.");
        messages.SetMissingKeyOrValueAccessor(() => "Este campo es obligatorio.");
        messages.SetMissingRequestBodyRequiredValueAccessor(() => "La petición no contiene datos.");
    }

    public void CreateValidationMetadata(ValidationMetadataProviderContext context)
    {
        var validators = context.ValidationMetadata.ValidatorMetadata;

        // Números, fechas y opciones son obligatorios sin atributo y MVC avisaría en inglés
        // en el navegador: se les añade el atributo para poder darle un mensaje.
        var type = context.Key.ModelType;
        if (context.Key.MetadataKind == ModelMetadataKind.Property &&
            type.IsValueType && Nullable.GetUnderlyingType(type) is null &&
            !validators.OfType<RequiredAttribute>().Any())
        {
            validators.Add(new RequiredAttribute());
        }

        foreach (var attribute in validators.OfType<ValidationAttribute>())
        {
            if (attribute.ErrorMessageResourceName is null &&
                (attribute.ErrorMessage is null || BuiltInMessages.Contains(attribute.ErrorMessage)))
            {
                attribute.ErrorMessage = MessageFor(attribute);
            }
        }
    }

    // {0} es el nombre visible del campo; el resto depende de cada atributo.
    private static string MessageFor(ValidationAttribute attribute) => attribute switch
    {
        RequiredAttribute => "El campo {0} es obligatorio.",
        StringLengthAttribute { MinimumLength: > 0 } => "El campo {0} debe tener entre {2} y {1} caracteres.",
        StringLengthAttribute => "El campo {0} no puede superar los {1} caracteres.",
        MinLengthAttribute => "El campo {0} debe tener al menos {1} caracteres.",
        MaxLengthAttribute => "El campo {0} no puede superar los {1} caracteres.",
        RangeAttribute => "El campo {0} debe estar entre {1} y {2}.",
        EmailAddressAttribute => "El campo {0} no es un email válido.",
        CompareAttribute => "Los campos {0} y {1} no coinciden.",
        _ => "El campo {0} no es válido."
    };
}

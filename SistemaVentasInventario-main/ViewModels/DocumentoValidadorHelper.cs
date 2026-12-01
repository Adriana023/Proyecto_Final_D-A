using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;

namespace SistemaVentasInventario.ViewModels
{
    public static class DocumentoValidadorHelper
    {
        private static readonly Regex SoloCeros = new(@"^0+$", RegexOptions.Compiled);
        private static readonly Regex CaracterRepetido = new(@"^(.)\1+$", RegexOptions.Compiled);
        private static readonly Regex DniRegex = new(@"^\d{8}$", RegexOptions.Compiled);
        private static readonly Regex CeRegex = new(@"^[A-Z0-9]{9,12}$", RegexOptions.Compiled);
        private static readonly Regex RucRegex = new(@"^(10|15|17|20)\d{9}$", RegexOptions.Compiled);

        public static IEnumerable<ValidationResult> Validar(
            string? tipoDocumento,
            string? numeroDocumento,
            string propTipo,
            string propNumero)
        {
            var tipo = (tipoDocumento ?? string.Empty).Trim().ToUpperInvariant();
            var doc = (numeroDocumento ?? string.Empty).Trim().ToUpperInvariant();

            if (string.IsNullOrWhiteSpace(tipo) ||
                (tipo != "DNI" && tipo != "CE" && tipo != "RUC"))
            {
                yield return new ValidationResult(
                    "Selecciona un tipo de documento válido (DNI, Carné de extranjería o RUC).",
                    new[] { propTipo });
            }

            if (string.IsNullOrWhiteSpace(doc))
            {
                yield return new ValidationResult(
                    "Ingresa el número de documento.",
                    new[] { propNumero });
                yield break;
            }

            if (doc.Contains(' '))
            {
                yield return new ValidationResult(
                    "El número de documento no puede contener espacios.",
                    new[] { propNumero });
                yield break;
            }

            if (SoloCeros.IsMatch(doc) || CaracterRepetido.IsMatch(doc))
            {
                yield return new ValidationResult(
                    "El número de documento no puede estar formado por ceros ni caracteres repetidos.",
                    new[] { propNumero });
                yield break;
            }

            switch (tipo)
            {
                case "DNI":
                    if (!DniRegex.IsMatch(doc))
                    {
                        yield return new ValidationResult(
                            "El DNI debe tener exactamente 8 dígitos numéricos.",
                            new[] { propNumero });
                    }
                    break;

                case "CE":
                    if (!CeRegex.IsMatch(doc))
                    {
                        yield return new ValidationResult(
                            "El Carné de extranjería debe tener entre 9 y 12 caracteres alfanuméricos.",
                            new[] { propNumero });
                    }
                    break;

                case "RUC":
                    if (!RucRegex.IsMatch(doc))
                    {
                        yield return new ValidationResult(
                            "El RUC debe tener 11 dígitos numéricos y empezar con 10, 15, 17 o 20.",
                            new[] { propNumero });
                    }
                    break;
            }
        }
    }
}
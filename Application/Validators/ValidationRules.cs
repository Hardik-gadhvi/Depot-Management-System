using FluentValidation;

namespace Application.Validators
{
    /// <summary>
    /// Rules that recur across the procurement and stock DTOs. Defined once so
    /// "quantity must be positive" means exactly the same thing — and reads the
    /// same way to the user — on a request, an order and a receipt.
    /// </summary>
    public static class ValidationRules
    {
        /// <summary>Largest quantity a single line may carry. Guards against a slipped decimal point.</summary>
        public const decimal MaxLineQuantity = 1_000_000m;

        public static IRuleBuilderOptions<T, Guid> MustBeProvidedId<T>(
            this IRuleBuilder<T, Guid> rule,
            string label)
        {
            return rule
                .NotEmpty()
                .WithMessage($"{label} is required.");
        }

        /// <summary>Shortest password accepted anywhere in the system.</summary>
        public const int MinimumPasswordLength = 10;

        /// <summary>
        /// Length carries most of the strength; the character classes are there
        /// because these passwords are set by an administrator rather than chosen
        /// by the person who will use them, which keeps generated ones from being
        /// trivial. Stated once so creating an account and resetting its password
        /// cannot drift apart.
        /// </summary>
        public static IRuleBuilderOptions<T, string> MustBeAUsablePassword<T>(
            this IRuleBuilder<T, string> rule)
        {
            return rule
                .NotEmpty().WithMessage("Password is required.")
                .MinimumLength(MinimumPasswordLength)
                .WithMessage($"Password must be at least {MinimumPasswordLength} characters.")
                .MaximumLength(128).WithMessage("Password must be 128 characters or fewer.")
                .Matches("[A-Z]").WithMessage("Password must contain an uppercase letter.")
                .Matches("[a-z]").WithMessage("Password must contain a lowercase letter.")
                .Matches("[0-9]").WithMessage("Password must contain a digit.");
        }

        public static IRuleBuilderOptions<T, decimal> MustBeAPositiveQuantity<T>(
            this IRuleBuilder<T, decimal> rule)
        {
            return rule
                .GreaterThan(0)
                .WithMessage("Quantity must be greater than zero.")
                .LessThanOrEqualTo(MaxLineQuantity)
                .WithMessage($"Quantity must not exceed {MaxLineQuantity:N0}.");
        }

        /// <summary>
        /// A part may appear only once per document. Two lines for the same part
        /// are almost always a UI mistake, and they make received-versus-ordered
        /// reconciliation ambiguous.
        /// </summary>
        public static IRuleBuilderOptions<T, IList<TItem>> MustHaveDistinctParts<T, TItem>(
            this IRuleBuilder<T, IList<TItem>> rule,
            Func<TItem, Guid> partSelector)
        {
            return rule
                .Must(items => items is null || items.Select(partSelector).Distinct().Count() == items.Count)
                .WithMessage("The same part appears more than once. Combine the lines into a single entry.");
        }
    }
}

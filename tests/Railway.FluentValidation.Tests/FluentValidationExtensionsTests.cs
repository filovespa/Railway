using FluentValidation;
using FluentValidation.Results;
using Railway.Core;
using Railway.Validation;
using Xunit;

namespace Railway.FluentValidation.Tests;

public class FluentValidationExtensionsTests
{
    private sealed record Address(string City);
    private sealed record Item(string Name);
    private sealed record Order(string Customer, Address Address, List<Item> Items);

    private sealed class AddressValidator : AbstractValidator<Address>
    {
        public AddressValidator() => RuleFor(a => a.City).NotEmpty().WithMessage("city required");
    }

    private sealed class OrderValidator : AbstractValidator<Order>
    {
        public OrderValidator()
        {
            RuleFor(o => o.Customer).NotEmpty().WithErrorCode("Customer.Empty").WithMessage("customer required");
            RuleFor(o => o.Address).SetValidator(new AddressValidator());
            RuleForEach(o => o.Items).ChildRules(item => item.RuleFor(i => i.Name).NotEmpty());
        }
    }

    private static readonly Order ValidOrder = new("Ada", new Address("Torino"), [new Item("pen")]);

    private static InlineValidator<T> ValidatorWith<T>(Action<InlineValidator<T>> rules)
    {
        var validator = new InlineValidator<T>();
        rules(validator);
        return validator;
    }

    [Fact]
    public void ValidModel_ReturnsTheSameInstance()
    {
        var result = new OrderValidator().ValidateToResult(ValidOrder);

        Assert.Same(ValidOrder, result.Value);
    }

    [Fact]
    public void InvalidModel_KeepsEveryFailureInOrder_WithNestedFields()
    {
        var order = new Order("", new Address(""), [new Item(""), new Item("pen"), new Item("")]);

        var errors = new OrderValidator().ValidateToResult(order).Errors;

        Assert.Equal(["Customer", "Address.City", "Items[0].Name", "Items[2].Name"], errors.Select(e => e.Field));
        Assert.Equal(Error.Validation("Customer.Empty", "customer required", "Customer"), errors[0]);
        Assert.Equal(Error.Validation("NotEmptyValidator", "city required", "Address.City"), errors[1]);
    }

    [Fact]
    public void WholeModelRule_HasNoField()
    {
        var validator = ValidatorWith<Order>(v =>
            v.RuleFor(o => o).Must(o => o.Items.Count > 0).WithErrorCode("Order.Empty").WithMessage("no items"));

        var result = validator.ValidateToResult(ValidOrder with { Items = [] });

        Assert.Equal(Error.Validation("Order.Empty", "no items"), Assert.Single(result.Errors));
    }

    [Fact]
    public void CustomRule_AddFailureWithoutCode_GetsTheFallbackCode()
    {
        var validator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Custom((_, context) =>
        {
            context.AddFailure("on the property");
            context.AddFailure("Other", "on another property");
            context.AddFailure(new ValidationFailure("Coded", "with code") { ErrorCode = "My.Code" });
        }));

        var result = validator.ValidateToResult(ValidOrder);

        Assert.Equal(
            [
                Error.Validation("Validation", "on the property", "Customer"),
                Error.Validation("Validation", "on another property", "Other"),
                Error.Validation("My.Code", "with code", "Coded"),
            ],
            result.Errors);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void HandMadeFailure_WithMissingParts_HasNoNullCodeOrMessage(string? missing)
    {
        var failure = new ValidationFailure(missing, missing) { ErrorCode = missing };

        var result = new global::FluentValidation.Results.ValidationResult([failure]).ToValidationResult(1);

        Assert.Equal(Error.Validation("Validation", ""), Assert.Single(result.Errors));
    }

    [Theory]
    [InlineData(Severity.Error)]
    [InlineData(Severity.Warning)]
    [InlineData(Severity.Info)]
    public void AnySeverity_IsAFailure(Severity severity)
    {
        var validator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Length(10).WithSeverity(severity));

        Assert.True(validator.ValidateToResult(ValidOrder).IsFailure);
    }

    [Fact]
    public void ToValidationResult_WorksWithRuleSets()
    {
        var validator = ValidatorWith<Order>(v =>
            v.RuleSet("Create", () => v.RuleFor(o => o.Customer).Length(10)));

        var result = validator.Validate(ValidOrder, o => o.IncludeRuleSets("Create")).ToValidationResult(ValidOrder);

        Assert.True(validator.ValidateToResult(ValidOrder).IsSuccess);
        Assert.Equal("Customer", Assert.Single(result.Errors).Field);
    }

    private static Exception ExceptionOf<T>(ValidationResult<T> result) =>
        Assert.IsType<ExceptionError>(Assert.Single(result.Errors)).Exception;

    [Fact]
    public async Task NullModel_IsAnUnexpectedFailure()
    {
        var validator = new OrderValidator();

        Assert.IsType<InvalidOperationException>(ExceptionOf(validator.ValidateToResult(null!)));
        Assert.IsType<InvalidOperationException>(ExceptionOf(await validator.ValidateToResultAsync(null!)));
    }

    private sealed class NullAwareValidator : AbstractValidator<Order>
    {
        protected override bool PreValidate(
            ValidationContext<Order> context, global::FluentValidation.Results.ValidationResult result)
        {
            if (context.InstanceToValidate is not null)
                return true;

            result.Errors.Add(new ValidationFailure("", "order required") { ErrorCode = "Order.Required" });
            return false;
        }
    }

    [Fact]
    public void NullModel_HandledInPreValidate_IsAFailure()
    {
        var result = new NullAwareValidator().ValidateToResult(null!);

        Assert.Equal(Error.Validation("Order.Required", "order required"), Assert.Single(result.Errors));
    }

    private static InlineValidator<Order> AsyncValidator(Func<CancellationToken, Task<bool>> rule) =>
        ValidatorWith<Order>(v => v.RuleFor(o => o.Customer)
            .MustAsync((_, token) => rule(token)).WithErrorCode("Customer.Taken").WithMessage("taken"));

    private static async Task<bool> Later(bool outcome)
    {
        await Task.Yield();
        return outcome;
    }

    [Fact]
    public async Task AsyncRules_AreAwaited()
    {
        var passed = await AsyncValidator(_ => Later(true)).ValidateToResultAsync(ValidOrder);
        var failed = await AsyncValidator(_ => Later(false)).ValidateToResultAsync(ValidOrder);

        Assert.Same(ValidOrder, passed.Value);
        Assert.Equal(Error.Validation("Customer.Taken", "taken", "Customer"), Assert.Single(failed.Errors));
    }

    [Fact]
    public void AsyncRules_InTheSyncVersion_AreAnUnexpectedFailure()
    {
        var result = AsyncValidator(_ => Later(true)).ValidateToResult(ValidOrder);

        Assert.IsType<AsyncValidatorInvokedSynchronouslyException>(ExceptionOf(result));
    }

    [Fact]
    public async Task Cancellation_ReachesTheRunningRule_AndPropagates()
    {
        using var source = new CancellationTokenSource();
        var validator = AsyncValidator(async token =>
        {
            source.Cancel();
            await Task.Delay(Timeout.Infinite, token);
            return true;
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => validator.ValidateToResultAsync(ValidOrder, source.Token));
    }

    [Fact]
    public async Task ExceptionInsideARule_BecomesAFailure()
    {
        var down = new InvalidOperationException("database down");
        var syncValidator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Must(_ => throw down));

        Assert.Same(down, ExceptionOf(syncValidator.ValidateToResult(ValidOrder)));
        Assert.Same(down, ExceptionOf(await AsyncValidator(_ => throw down).ValidateToResultAsync(ValidOrder)));
    }

    [Fact]
    public async Task TimeoutInsideARule_BecomesAFailure()
    {
        // Così HttpClient segnala un proprio timeout.
        var timeout = new TaskCanceledException("timeout", new TimeoutException());

        var result = await AsyncValidator(_ => throw timeout).ValidateToResultAsync(ValidOrder);

        Assert.Same(timeout, ExceptionOf(result));
    }
}

using FluentValidation;
using FluentValidation.Results;
using Railway.Core;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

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

    [TestMethod]
    public void ValidModel_ReturnsTheSameInstance()
    {
        var result = new OrderValidator().ValidateToResult(ValidOrder);

        Assert.AreSame(ValidOrder, result.Value);
    }

    [TestMethod]
    public void InvalidModel_KeepsEveryFailureInOrder_WithNestedFields()
    {
        var order = new Order("", new Address(""), [new Item(""), new Item("pen"), new Item("")]);

        var errors = new OrderValidator().ValidateToResult(order).Errors;

        Assert.AreEqual(["Customer", "Address.City", "Items[0].Name", "Items[2].Name"], errors.Select(e => e.Field));
        Assert.AreEqual(Error.Validation("Customer.Empty", "customer required", "Customer"), errors[0]);
        Assert.AreEqual(Error.Validation("NotEmptyValidator", "city required", "Address.City"), errors[1]);
    }

    [TestMethod]
    public void WholeModelRule_HasNoField()
    {
        var validator = ValidatorWith<Order>(v =>
            v.RuleFor(o => o).Must(o => o.Items.Count > 0).WithErrorCode("Order.Empty").WithMessage("no items"));

        var result = validator.ValidateToResult(ValidOrder with { Items = [] });

        Assert.AreEqual(Error.Validation("Order.Empty", "no items"), TestAssert.Single(result.Errors));
    }

    [TestMethod]
    public void CustomRule_AddFailureWithoutCode_GetsTheFallbackCode()
    {
        var validator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Custom((_, context) =>
        {
            context.AddFailure("on the property");
            context.AddFailure("Other", "on another property");
            context.AddFailure(new ValidationFailure("Coded", "with code") { ErrorCode = "My.Code" });
        }));

        var result = validator.ValidateToResult(ValidOrder);

        Assert.AreEqual(
            [
                Error.Validation("Validation", "on the property", "Customer"),
                Error.Validation("Validation", "on another property", "Other"),
                Error.Validation("My.Code", "with code", "Coded"),
            ],
            result.Errors);
    }

        [TestMethod]
        [DataRow(null)]
    [DataRow("")]
    public void HandMadeFailure_WithMissingParts_HasNoNullCodeOrMessage(string? missing)
    {
        var failure = new ValidationFailure(missing, missing) { ErrorCode = missing };

        var result = new global::FluentValidation.Results.ValidationResult([failure]).ToValidationResult(1);

        Assert.AreEqual(Error.Validation("Validation", ""), TestAssert.Single(result.Errors));
    }

        [TestMethod]
        [DataRow(Severity.Error)]
    [DataRow(Severity.Warning)]
    [DataRow(Severity.Info)]
    public void AnySeverity_IsAFailure(Severity severity)
    {
        var validator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Length(10).WithSeverity(severity));

        Assert.IsTrue(validator.ValidateToResult(ValidOrder).IsFailure);
    }

    [TestMethod]
    public void ToValidationResult_WorksWithRuleSets()
    {
        var validator = ValidatorWith<Order>(v =>
            v.RuleSet("Create", () => v.RuleFor(o => o.Customer).Length(10)));

        var result = validator.Validate(ValidOrder, o => o.IncludeRuleSets("Create")).ToValidationResult(ValidOrder);

        Assert.IsTrue(validator.ValidateToResult(ValidOrder).IsSuccess);
        Assert.AreEqual("Customer", TestAssert.Single(result.Errors).Field);
    }

    [TestMethod]
    public async Task NullModel_Throws()
    {
        var validator = new OrderValidator();

        Assert.ThrowsException<InvalidOperationException>(() => validator.ValidateToResult(null!));
        await Assert.ThrowsExceptionAsync<InvalidOperationException>(() => validator.ValidateToResultAsync(null!));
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

    [TestMethod]
    public void NullModel_HandledInPreValidate_IsAFailure()
    {
        var result = new NullAwareValidator().ValidateToResult(null!);

        Assert.AreEqual(Error.Validation("Order.Required", "order required"), TestAssert.Single(result.Errors));
    }

    private static InlineValidator<Order> AsyncValidator(Func<CancellationToken, Task<bool>> rule) =>
        ValidatorWith<Order>(v => v.RuleFor(o => o.Customer)
            .MustAsync((_, token) => rule(token)).WithErrorCode("Customer.Taken").WithMessage("taken"));

    private static async Task<bool> Later(bool outcome)
    {
        await Task.Yield();
        return outcome;
    }

    [TestMethod]
    public async Task AsyncRules_AreAwaited()
    {
        var passed = await AsyncValidator(_ => Later(true)).ValidateToResultAsync(ValidOrder);
        var failed = await AsyncValidator(_ => Later(false)).ValidateToResultAsync(ValidOrder);

        Assert.AreSame(ValidOrder, passed.Value);
        Assert.AreEqual(Error.Validation("Customer.Taken", "taken", "Customer"), TestAssert.Single(failed.Errors));
    }

    [TestMethod]
    public void AsyncRules_InTheSyncVersion_Throw() =>
        Assert.ThrowsException<AsyncValidatorInvokedSynchronouslyException>(
            () => AsyncValidator(_ => Later(true)).ValidateToResult(ValidOrder));

    [TestMethod]
    public async Task Cancellation_ReachesTheRunningRule_AndPropagates()
    {
        using var source = new CancellationTokenSource();
        var validator = AsyncValidator(async token =>
        {
            source.Cancel();
            await Task.Delay(TimeSpan.FromSeconds(10), token);
            return true;
        });

        await Assert.ThrowsExceptionAsync<OperationCanceledException>(
            () => validator.ValidateToResultAsync(ValidOrder, source.Token));
    }

    [TestMethod]
    public async Task ExceptionInsideARule_Propagates()
    {
        var down = new InvalidOperationException("database down");
        var syncValidator = ValidatorWith<Order>(v => v.RuleFor(o => o.Customer).Must(_ => throw down));

        Assert.AreSame(down, Assert.ThrowsException<InvalidOperationException>(() => syncValidator.ValidateToResult(ValidOrder)));
        Assert.AreSame(down, await Assert.ThrowsExceptionAsync<InvalidOperationException>(
            () => AsyncValidator(_ => throw down).ValidateToResultAsync(ValidOrder)));
    }
}

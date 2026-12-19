using FluentValidation;
using Railway.Core;
using Railway.FluentValidation;
using Railway.Validation;
using Xunit;

// Fuori da Railway.*, come il codice di chi usa la libreria: il test è anche che questo file compili.
namespace Consumer.Tests;

public class ConsumerTests
{
    private sealed record Customer(string Name);
    private sealed record Payment(decimal Amount);
    private sealed record Order(Customer Customer, Payment Payment);

    private sealed class CustomerValidator : AbstractValidator<Customer>
    {
        public CustomerValidator() => RuleFor(c => c.Name).NotEmpty();
    }

    private sealed class PaymentValidator : AbstractValidator<Payment>
    {
        public PaymentValidator() => RuleFor(p => p.Amount).GreaterThan(0);
    }

    private static async Task<ValidationResult<Order>> CreateOrder(Customer customer, Payment payment) =>
        Check.Combine(
                new CustomerValidator().ValidateToResult(customer),
                await new PaymentValidator().ValidateToResultAsync(payment))
            .Map((c, p) => new Order(c, p));

    [Fact]
    public async Task Combine_BuildsTheOrder_WhenBothAreValid()
    {
        var order = await CreateOrder(new Customer("Ada"), new Payment(10));

        Assert.Equal(new Order(new Customer("Ada"), new Payment(10)), order.Value);
    }

    [Fact]
    public async Task Combine_CollectsTheErrorsOfBothValidators()
    {
        var order = await CreateOrder(new Customer(""), new Payment(0));

        Assert.Equal(["Name", "Amount"], order.Errors.Select(e => e.Field));
        Assert.All(order.Errors, e => Assert.Equal(ErrorType.Validation, e.Type));
    }

    [Fact]
    public void FluentValidator_CombinesWithARailwayCheck()
    {
        var quantity = Check.For(0).EnsureAll(q => q > 0, Error.Validation("Quantity", "must be positive", "Quantity")).Build();

        var result = Check.Combine(new CustomerValidator().ValidateToResult(new Customer("")), quantity);

        Assert.Equal(["Name", "Quantity"], result.Errors.Select(e => e.Field));
    }

    [Fact]
    public void ValidatorInjectedAsInterface_InfersTheModelType()
    {
        IValidator<Customer> validator = new CustomerValidator();

        ValidationResult<Customer> result = validator.ValidateToResult(new Customer("Ada"));

        Assert.True(result.IsSuccess);
    }
}

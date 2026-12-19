using System.ComponentModel.DataAnnotations;
using Railway.Core;
using Railway.Validation;
using Microsoft.VisualStudio.TestTools.UnitTesting;

// Fuori da Railway.*, come il codice di chi usa la libreria: il test è che questo file compili.
namespace Consumer.Tests;

public class DataAnnotationsClashTests : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) => [];

    [TestMethod]
    public void Check_WorksNextToDataAnnotations()
    {
        var name = Check.For("x").EnsureAll(s => s.Length > 0, Error.Validation("Name", "required")).Build();

        Assert.IsTrue(Check.Combine(name, name).IsSuccess);
    }
}

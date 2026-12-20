using System.ComponentModel.DataAnnotations;
using ProjectManager.Web.Models;
using ProjectManager.Web.Services;

namespace ProjectManager.Tests;
public class WorkValidationTests
{
    [Theory]
    [InlineData("")]
    [InlineData("    ")]
    public void RejectsMissingProjectName(string name) => Assert.False(Valid(new ProjectInput { Name = name }));
    [Fact]
    public void RejectsTaskTitleExceedingOneHundred() => Assert.False(Valid(new TaskInput { Title = new string('x', 101) }));
    [Fact]
    public void AcceptsUkrainianTaskTitle() => Assert.True(Valid(new TaskInput { Title = "Перевірити звіт" }));
    [Theory]
    [InlineData(0, 0, 0)]
    [InlineData(1, 3, 33)]
    [InlineData(2, 3, 67)]
    [InlineData(3, 3, 100)]
    public void ProjectProgress(int done, int all, int expected) => Assert.Equal(expected, ProjectService.Percent(done, all));
    private static bool Valid(object item) => Validator.TryValidateObject(item, new ValidationContext(item), [], true);
}

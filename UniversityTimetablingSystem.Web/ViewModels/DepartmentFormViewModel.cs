using System.ComponentModel.DataAnnotations;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class DepartmentFormViewModel
{
    public int? Id { get; set; }

    [Required(ErrorMessage = "College is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a college.")]
    public int CollegeId { get; set; }

    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(20, ErrorMessage = "Code must be at most 20 characters.")]
    [RegularExpression(@"^[A-Z0-9]+$", ErrorMessage = "Code must be uppercase letters/digits with no spaces.")]
    public string Code { get; set; } = "";

    [Required(ErrorMessage = "English name is required.")]
    [MaxLength(150)]
    public string NameEn { get; set; } = "";

    [Required(ErrorMessage = "Arabic name is required.")]
    [MaxLength(150)]
    public string NameAr { get; set; } = "";

    public bool IsActive { get; set; } = true;
}

using System.ComponentModel.DataAnnotations;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Web.ViewModels;

public class ProgramFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(20)]
    [RegularExpression(@"^[A-Z0-9]+$", ErrorMessage = "Code must be uppercase letters/digits with no spaces.")]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "English name is required.")] [MaxLength(150)] public string NameEn { get; set; } = "";
    [Required(ErrorMessage = "Arabic name is required.")] [MaxLength(150)] public string NameAr { get; set; } = "";
    [Required(ErrorMessage = "Department is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a department.")]
    public int DepartmentId { get; set; }
    [Range(1, 8, ErrorMessage = "Duration must be between 1 and 8 years.")] public int DurationYears { get; set; } = 4;
    public bool IsActive { get; set; } = true;
}

public class CourseFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(20)]
    [RegularExpression(@"^[A-Z0-9\-]+$", ErrorMessage = "Code must be uppercase letters, digits, or hyphens with no spaces.")]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "English name is required.")] [MaxLength(150)] public string NameEn { get; set; } = "";
    [Required(ErrorMessage = "Arabic name is required.")] [MaxLength(150)] public string NameAr { get; set; } = "";
    public int[]? ProgramIds { get; set; }
    public int[]? SemesterIds { get; set; }
    public List<CourseProgramPlanItemVm>? PlanItems { get; set; } = new();
    public CourseType Type { get; set; } = CourseType.Theory;
    [Range(0, 12)] public int LectureHours { get; set; } = 3;
    [Range(0, 12)] public int LabHours { get; set; } = 0;
    [Range(0, 14, ErrorMessage = "Sessions per week must be between 0 and 14.")] public int SessionsPerWeek { get; set; } = 2;
    [Range(0, 14, ErrorMessage = "Lab Sessions per week must be between 0 and 14.")] public int LabSessionsPerWeek { get; set; } = 0;
    [Range(1, 8, ErrorMessage = "Session duration must be between 1 and 8 hours.")] public int SessionDurationHours { get; set; } = 2;
    public int[]? TheoryInstructorIds { get; set; }
    public int[]? PracticalInstructorIds { get; set; }
    public int[]? InstructorIds { get; set; } // Legacy fallback
    public bool RequiresProjector { get; set; }
    public bool RequiresComputers { get; set; }
    public bool IsActive { get; set; } = true;
    public int[]? GroupIds { get; set; }

    public int[]? CollegeIds { get; set; }
    public int[]? DepartmentIds { get; set; }



    [Range(0, 12)] public int TutorialHours { get; set; } = 0;
    [Range(0, 12)] public int PracticalHours { get; set; } = 0;

    public RoomType? TheoryRoomType { get; set; }
    public RoomType? PracticalRoomType { get; set; }

    public bool ConfirmedInstructorOverlap { get; set; }
}

public class CourseProgramPlanItemVm
{
    public int ProgramId { get; set; }
    public string? ProgramName { get; set; }
    public int StudyYear { get; set; }
    public int? SemesterId { get; set; }
    public string? SemesterName { get; set; }
    public bool IsActive { get; set; } = true;

    // Per-Program Load Config
    [Range(0, 12)] public int? LectureHours { get; set; }
    [Range(0, 12)] public int? TutorialHours { get; set; }
    [Range(0, 12)] public int? PracticalHours { get; set; }
    [Range(0, 14)] public int? SessionsPerWeek { get; set; }
    [Range(0, 14)] public int? LabSessionsPerWeek { get; set; }
    [Range(1, 8)]  public int? SessionDurationHours { get; set; }
    public RoomType? TheoryRoomType { get; set; }
    public RoomType? PracticalRoomType { get; set; }
}

public class InstructorFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")] [MaxLength(30)] public string Code { get; set; } = "";
    [Required(ErrorMessage = "English name is required.")] [MaxLength(150)] public string NameEn { get; set; } = "";
    [Required(ErrorMessage = "Arabic name is required.")] [MaxLength(150)] public string NameAr { get; set; } = "";
    [MaxLength(100)] public string? Title { get; set; }
    [EmailAddress(ErrorMessage = "Please enter a valid email.")] [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(50)] public string? Phone { get; set; }
    [Required(ErrorMessage = "Department is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a department.")]
    public int DepartmentId { get; set; }
    [Range(1, 40, ErrorMessage = "Max hours must be between 1 and 40.")] public int MaxHoursPerWeek { get; set; } = 20;
    public InstructorType Type { get; set; } = InstructorType.Fixed;
    public AcademicQualification? AcademicQualification { get; set; }
    public bool IsActive { get; set; } = true;
    public int[]? CollegeIds { get; set; }
    public int[]? DepartmentIds { get; set; }
    public int[]? ProgramIds { get; set; }
    public int[]? CourseIds { get; set; }
    public List<string>? AvailabilityCells { get; set; }
}

public class InviteInstructorViewModel
{
    [Required, MaxLength(30)]
    public string Code { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string NameEn { get; set; } = string.Empty;

    [Required, MaxLength(150)]
    public string NameAr { get; set; } = string.Empty;

    [MaxLength(150)]
    public string? Email { get; set; }
    
    [Required, MaxLength(100)]
    public string Username { get; set; } = string.Empty;

    [Required, MinLength(6), MaxLength(100)]
    public string Password { get; set; } = string.Empty;
}
public class RoomFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(30)]
    [RegularExpression(@"^[A-Z0-9\-]+$", ErrorMessage = "Code must be uppercase letters/digits/hyphen only.")]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "Name is required.")] [MaxLength(150)] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Type is required.")] public RoomType Type { get; set; } = RoomType.LectureHall;
    [Range(1, 5000, ErrorMessage = "Capacity must be greater than 0.")] public int Capacity { get; set; } = 30;
    [Required(ErrorMessage = "Building is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a building.")]
    public int BuildingId { get; set; }
    [Range(0, 100, ErrorMessage = "Floor must be 0 or greater.")] public int Floor { get; set; } = 1;
    [MaxLength(20)] public string? RoomNumber { get; set; }
    public bool HasProjector { get; set; }
    public bool HasComputers { get; set; }
    public bool HasWhiteboard { get; set; } = true;
    public bool IsActive { get; set; } = true;
    [MaxLength(500)] public string? Notes { get; set; }
}

public class SemesterFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Arabic name is required.")] [MaxLength(150)] public string NameAr { get; set; } = "";
    [Required(ErrorMessage = "English name is required.")] [MaxLength(150)] public string NameEn { get; set; } = "";
    [Required(ErrorMessage = "Type is required.")] public SemesterType Type { get; set; } = SemesterType.Fall;
    [Required(ErrorMessage = "Academic Year is required.")]
    [MaxLength(20)]
    public string AcademicYear { get; set; } = "";
    [Required(ErrorMessage = "Status is required.")] public SemesterStatus Status { get; set; } = SemesterStatus.Upcoming;
    [Required(ErrorMessage = "Start Date is required.")] public DateTime StartDate { get; set; } = DateTime.Today;
    [Required(ErrorMessage = "End Date is required.")] public DateTime EndDate { get; set; } = DateTime.Today.AddMonths(4);
    public bool IsActive { get; set; } = true;
    public bool SetAsCurrent { get; set; }
}

public class TimeSlotFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Name is required.")] [MaxLength(50)] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Order is required.")]
    [Range(1, 999, ErrorMessage = "Order must be greater than 0.")]
    public int OrderIndex { get; set; } = 1;
    [Required(ErrorMessage = "Start Time is required.")] public TimeSpan StartTime { get; set; }
    [Required(ErrorMessage = "End Time is required.")] public TimeSpan EndTime { get; set; }
    public bool IsActive { get; set; } = true;
}

public class BuildingFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(20)]
    [RegularExpression(@"^[A-Z0-9\-]+$", ErrorMessage = "Code must be uppercase letters/digits/hyphen.")]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "English name is required.")] [MaxLength(150)] public string NameEn { get; set; } = "";
    [Required(ErrorMessage = "Arabic name is required.")] [MaxLength(150)] public string NameAr { get; set; } = "";
    [Required(ErrorMessage = "Floors Count is required.")]
    [Range(1, 100, ErrorMessage = "Floors Count must be greater than 0.")]
    public int FloorsCount { get; set; } = 1;
    [MaxLength(200)] public string? Location { get; set; }
    [MaxLength(500)] public string? Description { get; set; }
    public bool IsActive { get; set; } = true;
}

public class UserFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Username is required.")] [MaxLength(100)] public string Username { get; set; } = "";
    [Required(ErrorMessage = "Full name is required.")] [MaxLength(150)] public string FullName { get; set; } = "";
    [EmailAddress(ErrorMessage = "Please enter a valid email.")] [MaxLength(150)] public string? Email { get; set; }
    [MaxLength(100)] public string? Password { get; set; }
    [Required(ErrorMessage = "Role is required.")] public UserRole Role { get; set; } = UserRole.Instructor;
    public int? CollegeId { get; set; }
    public int? DepartmentId { get; set; }
    public int? ProgramId { get; set; }
    public bool IsActive { get; set; } = true;

    // Added for Permissions
    public Dictionary<string, bool> Permissions { get; set; } = new();
}

public class ResetPasswordViewModel
{
    [Required] public int Id { get; set; }
    [Required(ErrorMessage = "Password is required.")]
    [MinLength(6, ErrorMessage = "Password must be at least 6 characters.")]
    public string NewPassword { get; set; } = "";
    [Required(ErrorMessage = "Please confirm the password.")]
    [Compare(nameof(NewPassword), ErrorMessage = "Passwords do not match.")]
    public string ConfirmPassword { get; set; } = "";
}

public class GroupFormViewModel
{
    public int? Id { get; set; }
    [Required(ErrorMessage = "Code is required.")]
    [MaxLength(20)]
    [RegularExpression(@"^[A-Z0-9\-]+$", ErrorMessage = "Code must be uppercase letters/digits/hyphen.")]
    public string Code { get; set; } = "";
    [Required(ErrorMessage = "Name is required.")] [MaxLength(100)] public string Name { get; set; } = "";
    [Required(ErrorMessage = "Program is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a program.")]
    public int ProgramId { get; set; }
    [Required(ErrorMessage = "Semester is required.")]
    [Range(1, int.MaxValue, ErrorMessage = "Please select a semester.")]
    public int SemesterId { get; set; }
    [Range(1, 8, ErrorMessage = "Study year must be between 1 and 8.")] public int Year { get; set; } = 1;
    [Range(1, 50)] public int Section { get; set; } = 1;
    [Range(1, 1000, ErrorMessage = "Students must be greater than 0.")] public int StudentsCount { get; set; } = 25;
    public bool IsActive { get; set; } = true;
}

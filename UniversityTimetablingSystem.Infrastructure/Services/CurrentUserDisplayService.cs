using System.Threading.Tasks;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace UniversityTimetablingSystem.Infrastructure.Services;

public class CurrentUserDisplayService : ICurrentUserDisplayService
{
    private readonly AppDbContext _db;

    public CurrentUserDisplayService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<CurrentUserDisplayModel> GetCurrentUserDisplayAsync(int userId, string languageCode)
    {
        var model = new CurrentUserDisplayModel();

        if (userId <= 0) return model;

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null) return model;

        model.UserName = string.IsNullOrWhiteSpace(user.FullName) ? user.Username : user.FullName;
        model.Initials = !string.IsNullOrWhiteSpace(model.UserName) ? model.UserName.Substring(0, 1).ToUpper() : "U";

        bool isAr = languageCode == "ar";

        model.RoleDisplayName = user.Role switch
        {
            UserRole.SystemAdministrator => isAr ? "مدير النظام" : "System Administrator",
            UserRole.DeanOfFaculty => isAr ? "عميد الكلية" : "Dean of Faculty",
            UserRole.HeadOfDepartment => isAr ? "رئيس القسم" : "Head of Department",
            UserRole.QualityOfficer => isAr ? "مسؤول الجودة" : "Quality Officer",
            UserRole.AcademicCoordinator => isAr ? "منسق الجداول" : "Academic Coordinator",
            UserRole.Instructor => isAr ? "مدرس" : "Instructor",
            _ => isAr ? "مستخدم" : "User"
        };

        return model;
    }
}

using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Application.Interfaces;

public class CurrentUserDisplayModel
{
    public string UserName { get; set; } = string.Empty;
    public string Initials { get; set; } = "U";
    public string RoleDisplayName { get; set; } = "User";
}

public interface ICurrentUserDisplayService
{
    Task<CurrentUserDisplayModel> GetCurrentUserDisplayAsync(int userId, string languageCode);
}

using UniversityTimetablingSystem.Web.ViewModels;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace UniversityTimetablingSystem.Web.Services;

public interface IManualEditValidationService
{
    Task<ManualEditValidationResult> ValidateSessionAsync(SessionFormVm m);
}

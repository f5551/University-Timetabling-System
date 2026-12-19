using System.Threading.Tasks;
using UniversityTimetablingSystem.Web.ViewModels.Reports;

namespace UniversityTimetablingSystem.Web.Services;

public interface IReportsService
{
    Task<ProgramCourseAssignmentReportVm> GetProgramCourseAssignmentsAsync(ProgramCourseAssignmentReportVm filter);
    Task<ProgramReadinessReportVm> GetProgramReadinessAsync(ProgramReadinessReportVm filter);
    Task<CoursesByProgramReportVm> GetCoursesByProgramAsync(CoursesByProgramReportVm filter);
    Task<InstructorAssignmentsReportVm> GetInstructorAssignmentsAsync(InstructorAssignmentsReportVm filter);
    Task<InstructorWorkloadReportVm> GetInstructorWorkloadAsync(InstructorWorkloadReportVm filter);
    Task<RoomUtilizationReportVm> GetRoomUtilizationAsync(RoomUtilizationReportVm filter);
    Task<StudentGroupLoadReportVm> GetStudentGroupLoadAsync(StudentGroupLoadReportVm filter);
    Task<UnscheduledSessionsReportVm> GetUnscheduledSessionsAsync(UnscheduledSessionsReportVm filter);
    Task<ConflictsReportVm> GetConflictsAsync(ConflictsReportVm filter);
    Task<TimetableQualityReportVm> GetTimetableQualityAsync(TimetableQualityReportVm filter);
    Task PopulatePracticalCapacityAuditLookupsAsync(PracticalCapacityAuditReportVm filter);
    Task<PracticalCapacityAuditReportVm> GetPracticalCapacityAuditAsync(PracticalCapacityAuditReportVm filter);
}

namespace UniversityTimetablingSystem.Domain.Enums;

public enum UserRole { SystemAdministrator, AcademicCoordinator, Instructor, HeadOfDepartment, QualityOfficer, DeanOfFaculty }
public enum RoomType { LectureHall, TutorialRoom, Lab, ComputerLab, Studio, OutOfService, Auditorium }
public enum SemesterType { Fall, Spring, Summer }
public enum SemesterStatus { Upcoming, Current, Completed, Inactive }
public enum DayOfWeekEnum { Sunday, Monday, Tuesday, Wednesday, Thursday, Friday, Saturday }
public enum CourseType { Theory, Practical, Both }
public enum TimetableStatus { Draft, Published, Archived, Generated, SubmittedForApproval, UnderReview, NeedsRevision, Approved }

public enum ApprovalRoleKey { DeanOfFaculty, HeadOfDepartment, QualityOfficer }
public enum ApprovalDecisionStatus { Pending, Approved, Rejected, Waiting }
public enum ApprovalRequestStatus { Pending, InReview, NeedsRevision, Approved, Cancelled }
public enum InstructorProfileStatus { NotEntered, PendingApproval, Approved, Rejected }
public enum InstructorType { Fixed, Contracted }
public enum AcademicQualification { Bachelor, Master, PhD }
public enum InstructorSessionType { Theory, Practical, Tutorial }

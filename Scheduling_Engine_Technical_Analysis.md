# Scheduling Engine Technical Analysis Report

This is a comprehensive technical analysis of the current `Scheduling Engine` within the University Timetabling System. It is based on a direct review of the actual C# source code, controllers, and services.

---

## 1. Scheduling Engine Overview

* **Location:** The core scheduling logic is located in the `UniversityTimetablingSystem.SchedulingEngine` project, inside the file `Scheduler.cs`.
* **Architecture:** The logic is mostly contained within a single `Scheduler` class. However, the preparation of data and execution flow is tightly coupled with `Controllers/TimetablesController.cs`. 
* **Entry Point:** When you click "Generate", a POST request hits `TimetablesController.Generate()`. This method fetches all necessary data (Courses, Groups, Instructors, Rooms, TimeSlots) from `AppDbContext`, constructs `GenerationOptions`, and passes them to `_scheduler.Generate()`.
* **Output Creation:** The `Scheduler` generates a list of `ScheduleEntry` objects in memory. The `TimetablesController` then takes this list and saves it directly to the database via `_db.ScheduleEntries.AddRange()`.
* **Unscheduled Sessions Storage:** **There is no `UnscheduledSessions` table in the database.** The Unscheduled Sessions list you see on the Dashboard is dynamically calculated on the fly by `Infrastructure/Services/DashboardReportService.cs`. It compares the total required sessions (calculated from courses) against the actual `ScheduleEntries` in the database. 

---

## 2. Algorithm Used

* **Algorithm Type:** A very basic **Greedy Algorithm**. 
* **Backtracking:** **No.** It does not use Backtracking or Constraint Satisfaction Optimization (CSP). If it places a session in a time slot and later realizes it caused a problem for another course, it cannot go back and fix it.
* **Scoring / Weighting:** **No.** It does not score or weigh options. It takes the absolute first available slot.
* **Processing Order:** 
  1. It sorts courses by `SessionsPerWeek` descending (courses with the most sessions are scheduled first).
  2. For each course, it loops through its linked Student Groups.
  3. For each required session, it iterates through days sequentially (e.g., Sunday to Thursday).
  4. Inside each day, it iterates through time slots sequentially (e.g., 8:00 AM, 9:00 AM).
  5. It grabs the first available Instructor and the first available Room that fit the basic constraints.
* **Failures:** If it loops through all days and slots and fails to find a combination where the Group, Instructor, and Room are all free, it simply stops trying for that specific session. The session is discarded and the `Unscheduled` counter is incremented.

---

## 3. Generation Flow Step-by-Step

Based on `TimetablesController.cs` and `Scheduler.cs`:

1. **Delete Existing Entries:** `TimetablesController` deletes old `ScheduleEntries` (depending on the generation mode).
2. **Fetch Master Data:** Reads Courses, Groups, Instructors, Rooms, TimeSlots, and InstructorAvailability from the database.
3. **Filter by Parameters:** Filters Groups and Courses based on the Timetable's `ProgramId`, `SemesterId`, and `StudyYear`.
4. **Sort Courses:** `Scheduler.cs` sorts filtered courses descending by `SessionsPerWeek`.
5. **Group Matching:** For each course, it finds linked groups via the `CourseGroups` junction table. If none exist, it falls back to finding groups matching the course's `ProgramId` and `StudyYear`.
6. **Session Loop:** It calculates `theorySessions = SessionsPerWeek` and `labSessions = LabSessionsPerWeek`.
7. **Find Slot (The Greedy Loop):** For each session, it loops `Days` -> `TimeSlots`. 
8. **Check Group:** Checks if `groupBusy` contains this slot.
9. **Find Instructor:** Finds an instructor linked to the course (or department) who is not busy (`instructorBusy`) and is available in `InstructorAvailability`.
10. **Find Room:** Filters active rooms by capacity, projector/computer needs, and Room Type (`PracticalRoomType` for labs, `TheoryRoomType` for theory). Checks `roomBusy`.
11. **Assign:** If all three (Group, Instructor, Room) are found, it creates a `ScheduleEntry` in memory and marks them as busy.
12. **Database Save:** `TimetablesController` saves all generated entries to the database.

---

## 4. Database Entities Used

| Entity | Role in Generation | Potential Issues |
|---|---|---|
| **Timetables** | Provides config (AllowedDays, AllowedTimeSlots, ProgramId). | |
| **ScheduleEntries** | The final output saved to the DB. | |
| **Courses** | Source of `SessionsPerWeek`, `LabSessionsPerWeek`, Room Type requirements. | Uses `SessionsPerWeek` rather than raw L/T/P hours. |
| **Groups** | Students requiring the courses. Contains `StudentsCount`. | |
| **CourseGroups** | Links a course to specific groups. | **Major Risk:** If a course is linked to 5 groups, the engine schedules the full `SessionsPerWeek` 5 separate times (multiplying the load). |
| **Instructors** | Checked for department match or explicit assignment. | |
| **InstructorAvailability**| Hard constraint if `RespectInstructorAvailability` is true. | |
| **Rooms** | Filtered by Capacity, Type, Projector, Computers. | |
| **TimeSlots** | Ordered by `OrderIndex`. Filtered by `AllowedTimeSlotIds`. | |

*(Note: There is no `UnscheduledSessions` entity).*

---

## 5. Constraints Currently Applied

### Hard Constraints (Strictly enforced if toggled on):
* **No Double Booking:** `groupBusy`, `instructorBusy`, and `roomBusy` HashSets strictly prevent overlaps.
* **Allowed Days / Slots:** Respected.
* **Instructor Availability:** Respected (if `RespectInstructorAvailability` is true).
* **Room Capacity / Type:** Respected (if toggled on). Uses `TheoryRoomType` and `PracticalRoomType`.

### Soft Constraints (Missing or Ignored):
* **Balance Sessions Across Week:** **Not implemented.** Because it searches sequentially, it tends to pack all classes into Sunday and Monday mornings until rooms run out.
* **Max Hours Per Group Per Day:** The `GenerationOptions` has a `MaxHoursPerGroupPerDay` property, but it is **NEVER** checked inside the `Scheduler.cs` loop. 
* **Avoid Same Course Same Day:** **Not implemented.** A group could have 3 sessions of the same course on the exact same day if slots are available.
* **Avoid Consecutive Heavy Sessions:** Not implemented.

---

## 6. Course Hours and Sessions Logic

| Field / Logic | Current Usage | Problem Risk | Recommendation |
|---|---|---|---|
| **L/T/P Hours** | Used by Readiness Check to issue warnings. | **High:** The actual scheduling engine ignores these and relies entirely on `SessionsPerWeek` and `LabSessionsPerWeek`. | Unify logic so the engine derives required sessions directly from L/T/P and Duration. |
| **SessionsPerWeek** | Dictates exact number of theory sessions scheduled per group. | | Ensure UI accurately updates this when L/T/P changes. |
| **LabSessionsPerWeek**| Dictates exact number of practical sessions scheduled. | | |
| **Room Types** | Theory uses `TheoryRoomType` (or fallback). Practical uses `PracticalRoomType` (or Lab). | | Works as intended, assuming data is clean. |

---

## 7. Generation Behavior

* **Overwrite vs Missing:** `TimetablesController` does have logic to `RemoveRange(toDelete)` for existing entries. 
* **Manual Overrides:** The system does not currently seem to have a robust `IsManuallyEdited` flag handled inside the `Scheduler.cs` that locks sessions perfectly, though `ExistingEntries` are passed in to avoid overwriting them if the mode is configured to preserve them.

---

## 8. Readiness Check Integration

* **Service:** `SchedulingReadinessService.cs`
* **Relation to Generation:** It runs before generation. It detects missing instructors, oversized groups, and capacity overflows.
* **The Gap:** It allows generation to proceed if there are only "Warnings". For example, if "Total Required Sessions > Total Capacity" (which guarantees Unscheduled Sessions), it only issues a Warning, allowing the user to generate anyway and end up with a broken schedule.

---

## 9. Conflict Resolver Integration

* **Service:** `ScheduleConflictService` (or similar).
* **Integration:** It is run **after** the generation is complete and saved to the database. 
* **Behavior:** The `Scheduler.cs` prevents overlaps internally during generation. Therefore, conflicts usually only arise from Manual Edits done by users after generation, or if constraints were disabled during generation. 

---

## 10. Unscheduled Sessions Analysis (The Core Issue)

**Why did you get so many Unscheduled Sessions on your first run?**

1. **The Ghost Metric:** Because Unscheduled Sessions are calculated dynamically by `DashboardReportService.cs`, it estimates them using: `Required = SessionsPerWeek * NumberOfGroups`. If the engine failed to place them, or if the calculation mismatch occurs, they appear here.
2. **Greedy Algorithm Fragmentation:** The algorithm places courses sequentially. Sunday morning gets completely filled immediately. By the time it reaches the last few courses, there are no continuous blocks or matching rooms left.
3. **Course-Group Multiplier Effect (Likely the biggest culprit):**
   * Look at this code in `Scheduler.cs`: 
     `foreach (var group in courseGroups) { ScheduleSessions(...) }`
   * If a general course like "English 101" is linked to 5 Student Groups, the engine attempts to find a completely separate room and instructor for **each of the 5 groups individually**. It multiplies the required sessions massively.
4. **No Backtracking:** When it hits a dead end (e.g., a specific room is taken), it just gives up on that session and adds it to the "Unscheduled" tally. It does not try to move the conflicting session to another day.
5. **Missing Fallbacks:** If `TheoryRoomType` is set to "LectureHall" but none are available, it fails instantly. It doesn't fallback to "Classroom".

| Reason | Where in Code | Tracked? | Suggested Fix |
|---|---|---|---|
| Room/Time Fragmentation | `Scheduler.cs` | No (Discarded) | Upgrade to Backtracking or Constraint-Based algorithm. |
| Group Multiplication | `Scheduler.cs` (Group Loop) | No | Add logic for "Joint Lectures" (merging groups into one large hall). |
| Missing Room Type | `Scheduler.cs` (Room filter) | No | Add RoomType fallbacks in settings. |
| Max Hours Not Respected | `Scheduler.cs` | No | Implement `MaxHoursPerGroupPerDay` check inside the loop. |

---

## 11. Known Problems / Risks

1. **MaxHoursPerGroupPerDay is ignored:** The setting is passed to `GenerationOptions`, but the `Scheduler.cs` file completely ignores it. Groups can get 10 hours of classes in one day.
2. **Same Course Same Day:** Nothing prevents scheduling "Math 101" three times on Sunday for the same group.
3. **Diagnostics Lost:** `Scheduler.cs` produces a detailed `Diagnostics` list explaining exactly *why* a course failed to schedule (e.g., "Could not place CS101 for GroupA"). However, this list is not permanently saved to the database, making it impossible for the user to know why a session was left unscheduled after the fact.
4. **Dashboard Calculation Mismatch:** The `DashboardReportService` calculates Unscheduled Sessions by doing its own math. If a course has no assigned groups, the Dashboard flags it as Unscheduled, even if the engine intentionally skipped it.

---

## 12. Improvement Recommendations

**High Priority (To fix the massive Unscheduled Sessions immediately):**
* **Implement Joint Lectures:** If a course is shared by multiple groups, allow scheduling them in one large room at the same time, rather than multiplying the sessions by the number of groups.
* **Fix the Diagnostics:** Save the `result.Diagnostics` output to a new `GenerationLogs` table so you can actually read *why* it failed in the UI.

**Medium Priority:**
* **Enforce Soft Constraints:** Implement the `MaxHoursPerGroupPerDay` and "Avoid Same Course Same Day" checks in `Scheduler.cs` so the schedule is realistic for students.
* **Spread Across Week:** Change the slot selection from a strict sequential search (Sunday 8AM first always) to a randomized or balanced search to distribute the load evenly across the week.

---

## 13. Pseudocode of Current Algorithm

```text
Load courses, sort by SessionsPerWeek Descending
For each course:
    Find linked student groups
    For each group:
        RemainingTheory = course.SessionsPerWeek
        RemainingLab = course.LabSessionsPerWeek
        
        While RemainingTheory > 0:
            Placed = false
            For each Day (Sunday -> Thursday):
                For each TimeSlot (8:00 -> 16:00):
                    If Group is busy -> Continue
                    If no Instructor available/free -> Continue
                    If no Room available/free/matching type -> Continue
                    
                    Create ScheduleEntry(Group, Instructor, Room, Day, Slot)
                    Mark Group, Instructor, Room as busy
                    RemainingTheory--
                    Placed = true
                    Break
            If not Placed:
                Record "Failed to place" in memory
                UnscheduledCount++
                Break (Stop trying for this session)
```

---

## 14. Suggested Better Algorithm Direction

The current **Greedy Algorithm** is too simplistic for a real university environment. 

**Recommendation: Move to a Constraint-Based Approach (CSP) / Hybrid.**
1. **Short Term (Easiest):** Add basic Backtracking to the current C# code. If a session fails to place, find the session blocking it, un-schedule the blocker, schedule the new session, and try to place the blocker elsewhere.
2. **Long Term (Best):** Use a dedicated optimization library like **Google OR-Tools** (available in C#). You define the variables (Courses, Rooms, Slots) and constraints (Hard: No double booking. Soft: Prefer mornings, spread days). The solver mathematically guarantees the optimal schedule with the minimum possible unscheduled sessions. 

---
### Final Summary
The engine is currently a very fast, but very rigid Greedy Scheduler. The high number of Unscheduled Sessions you experienced is normal for this type of algorithm when room utilization gets high, because it cannot "re-arrange" existing blocks to make room for new ones. Furthermore, if your courses are linked to multiple groups, the engine multiplies the required sessions, drastically increasing the demand on rooms and instructors beyond your actual capacity.

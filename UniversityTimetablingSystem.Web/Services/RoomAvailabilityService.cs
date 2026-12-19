using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using UniversityTimetablingSystem.Application.Interfaces;
using UniversityTimetablingSystem.Domain.Enums;
using UniversityTimetablingSystem.Domain.Entities;
using UniversityTimetablingSystem.Infrastructure.Data;
using UniversityTimetablingSystem.Web.ViewModels.Rooms;
using UniversityTimetablingSystem.Web.Services.Interfaces;

namespace UniversityTimetablingSystem.Web.Services;

public class RoomAvailabilityService : IRoomAvailabilityService
{
    private readonly AppDbContext _db;
    private readonly IServiceProvider _serviceProvider;

    public RoomAvailabilityService(AppDbContext db, IServiceProvider serviceProvider)
    {
        _db = db;
        _serviceProvider = serviceProvider;
    }

    private IActivityLogService? ActivityLog => _serviceProvider.GetService(typeof(IActivityLogService)) as IActivityLogService;

    public async Task<RoomAvailabilityGridVm> GetAvailabilityGridAsync(RoomAvailabilityFilterVm filter)
    {
        var grid = new RoomAvailabilityGridVm
        {
            Filter = filter,
            Date = filter.Date,
            DayOfWeek = filter.Date.DayOfWeek
        };

        // 1. Fetch TimeSlots
        var timeSlots = await _db.TimeSlots.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.StartTime).ToListAsync();
        grid.TimeSlots = timeSlots.Select(t => new TimeSlotHeaderVm
        {
            Id = t.Id,
            Name = t.Name,
            StartTime = t.StartTime,
            EndTime = t.EndTime
        }).ToList();

        // 2. Fetch Rooms
        var roomsQuery = _db.Rooms.AsNoTracking().AsQueryable();
        if (filter.BuildingId.HasValue) roomsQuery = roomsQuery.Where(r => r.BuildingId == filter.BuildingId);
        if (filter.Floor.HasValue) roomsQuery = roomsQuery.Where(r => r.Floor == filter.Floor);
        if (filter.RoomType.HasValue) roomsQuery = roomsQuery.Where(r => r.Type == filter.RoomType);
        if (filter.MinCapacity.HasValue) roomsQuery = roomsQuery.Where(r => r.Capacity >= filter.MinCapacity);

        var rooms = await roomsQuery.OrderBy(r => r.Type).ThenBy(r => r.Code).ToListAsync();

        // 3. Fetch ScheduleEntries for this day
        int dayEnumVal = (int)grid.DayOfWeek;
        var scheduleEntriesQuery = _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Course)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .Include(e => e.Instructor)
            .Include(e => e.Timetable)
            .Where(e => (int)e.Day == dayEnumVal);

        if (filter.TimetableId.HasValue)
        {
            scheduleEntriesQuery = scheduleEntriesQuery.Where(e => e.TimetableId == filter.TimetableId);
        }
        else
        {
            // If no specific timetable is selected, we might want to only look at Current Timetables, 
            // but for safety we will load all for that day.
        }

        var scheduleEntries = await scheduleEntriesQuery.ToListAsync();

        // 4. Fetch RoomReservations for this date
        var reservations = await _db.RoomReservations.AsNoTracking()
            .Where(r => r.ReservationDate.Date == filter.Date.Date && !r.IsCancelled)
            .ToListAsync();

        // 5. Build Grid
        int totalSlots = rooms.Count * timeSlots.Count;
        int academicBusySlots = 0;
        int reservedSlots = 0;

        foreach (var r in rooms)
        {
            var row = new RoomAvailabilityRowVm
            {
                RoomId = r.Id,
                RoomCode = r.Code,
                RoomName = r.Name,
                Capacity = r.Capacity,
                RoomType = r.Type.ToString(),
                IsActive = r.IsActive
            };

            foreach (var ts in timeSlots)
            {
                var cell = new RoomAvailabilityCellVm
                {
                    TimeSlotId = ts.Id,
                    State = r.IsActive ? RoomCellState.Available : RoomCellState.Inactive
                };

                // Check Academic Busy
                var academicEntry = scheduleEntries.FirstOrDefault(e => e.RoomId == r.Id && e.TimeSlotId == ts.Id);
                if (academicEntry != null)
                {
                    cell.State = RoomCellState.AcademicBusy;
                    cell.CourseCode = academicEntry.Course?.Code;
                    cell.GroupName = academicEntry.Group?.Code;
                    cell.InstructorName = academicEntry.Instructor?.NameEn;
                    cell.TimetableName = academicEntry.Timetable?.Name;
                    academicBusySlots++;
                }
                else
                {
                    // Check Administrative Reserved
                    var res = reservations.FirstOrDefault(res => res.RoomId == r.Id && res.TimeSlotId == ts.Id);
                    if (res != null)
                    {
                        cell.State = RoomCellState.Reserved;
                        cell.ReservationId = res.Id;
                        cell.Reason = res.Reason;
                        cell.ReservedByUserName = res.ReservedByUserName;
                        reservedSlots++;
                    }
                }

                row.Cells.Add(cell);
            }

            grid.Rows.Add(row);
        }

        grid.TotalRooms = rooms.Count;
        grid.AcademicBusySlots = academicBusySlots;
        grid.ReservedSlots = reservedSlots;
        grid.AvailableSlots = totalSlots - academicBusySlots - reservedSlots;
        if (totalSlots > 0)
        {
            grid.UtilizationPercentage = Math.Round(((academicBusySlots + reservedSlots) / (double)totalSlots) * 100, 1);
        }

        return grid;
    }

    public async Task<(bool Success, string Message, int? ReservationId)> CreateSingleReservationAsync(CreateReservationVm model, string userId, string userName)
    {
        // 1. Validate Date and Day
        if (model.ReservationDate.Date < DateTime.Today)
            return (false, "Cannot reserve a room in the past.", null);

        var dayOfWeekEnum = model.ReservationDate.DayOfWeek;
        int dayEnumVal = (int)dayOfWeekEnum;

        // 2. Check Room Active
        var room = await _db.Rooms.FindAsync(model.RoomId);
        if (room == null) return (false, "Room not found.", null);
        if (!room.IsActive) return (false, "Room is currently inactive.", null);

        // 3. Check Academic Schedule
        bool isAcademicBusy = await _db.ScheduleEntries
            .AnyAsync(e => e.RoomId == model.RoomId && (int)e.Day == dayEnumVal && e.TimeSlotId == model.TimeSlotId);
        
        if (isAcademicBusy)
            return (false, "The room is scheduled for an academic session at this time.", null);

        // 4. Check Administrative Reservations
        bool isReserved = await _db.RoomReservations
            .AnyAsync(r => r.RoomId == model.RoomId && r.ReservationDate.Date == model.ReservationDate.Date && r.TimeSlotId == model.TimeSlotId && !r.IsCancelled);

        if (isReserved)
            return (false, "The room is already administratively reserved at this time.", null);

        // 5. Create
        var reservation = new RoomReservation
        {
            RoomId = model.RoomId,
            ReservationDate = model.ReservationDate.Date,
            DayOfWeek = dayOfWeekEnum,
            TimeSlotId = model.TimeSlotId,
            Reason = model.Reason,
            Notes = model.Notes,
            ReservedByUserId = userId,
            ReservedByUserName = userName,
            CreatedAt = DateTime.UtcNow,
            IsCancelled = false
        };

        _db.RoomReservations.Add(reservation);
        await _db.SaveChangesAsync();

        try
        {
            if (ActivityLog != null)
                await ActivityLog.LogCreateAsync("Rooms", "RoomReservation", reservation.Id, $"Room {room.Code}", $"Created single reservation for Room {room.Code} on {reservation.ReservationDate:yyyy-MM-dd}. Reason: {reservation.Reason}");
        } catch { /* ignore */ }

        return (true, "Reservation created successfully.", reservation.Id);
    }

    public async Task<(bool Success, string Message)> CancelReservationAsync(int id, string userId, string reason)
    {
        var res = await _db.RoomReservations.FindAsync(id);
        if (res == null) return (false, "Reservation not found.");
        if (res.IsCancelled) return (false, "Reservation is already cancelled.");

        res.IsCancelled = true;
        res.CancelledAt = DateTime.UtcNow;
        res.CancelledByUserId = userId;
        res.CancellationReason = reason;

        await _db.SaveChangesAsync();

        try
        {
            if (ActivityLog != null)
                await ActivityLog.LogUpdateAsync("Rooms", "RoomReservation", res.Id, $"Room {res.RoomId}", $"Cancelled reservation for Room {res.RoomId}. Reason: {reason}");
        } catch { /* ignore */ }

        return (true, "Reservation cancelled successfully.");
    }

    public async Task<ReservationDetailsVm?> GetReservationDetailsAsync(int id)
    {
        var res = await _db.RoomReservations
            .Include(r => r.Room)
            .Include(r => r.TimeSlot)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (res == null) return null;

            return new ReservationDetailsVm
        {
            Id = res.Id,
            RoomCode = res.Room?.Code ?? "",
            RoomName = res.Room?.Name ?? "",
            ReservationDate = res.ReservationDate,
            TimeSlotName = res.TimeSlot?.Name ?? "",
            ReasonText = res.Reason.ToString(),
            Notes = res.Notes,
            ReservedByUserName = res.ReservedByUserName,
            CreatedAt = res.CreatedAt,
            IsCancelled = res.IsCancelled,
            CancellationReason = res.CancellationReason
        };
    }

    public async Task<PreviewRecurringResponseVm> PreviewRecurringAsync(PreviewRecurringRequestVm request)
    {
        var response = new PreviewRecurringResponseVm { Success = true, RequiresAlternatives = false };
        
        var dates = Enumerable.Range(0, request.RepeatCount)
            .Select(offset => request.ReservationDate.AddDays(offset))
            .ToList();

        var targetRoom = await _db.Rooms.FindAsync(request.RoomId);
        if (targetRoom == null) 
        {
            response.Success = false;
            response.FailureReasons.Add("Target room not found.");
            return response;
        }

        var timeSlot = await _db.TimeSlots.FindAsync(request.TimeSlotId);
        if (timeSlot == null)
        {
            response.Success = false;
            response.FailureReasons.Add("Target time slot not found.");
            return response;
        }

        var allRooms = await _db.Rooms.Where(r => r.IsActive).ToListAsync();
        var allTimeSlots = await _db.TimeSlots.OrderBy(t => t.StartTime).ToListAsync();
        var timeSlotIndex = allTimeSlots.FindIndex(t => t.Id == request.TimeSlotId);

        foreach (var date in dates)
        {
            var originalSlotDto = new ReservationSlotDto
            {
                RoomId = request.RoomId,
                Date = date,
                TimeSlotId = request.TimeSlotId,
                RoomCode = targetRoom.Code,
                RoomType = targetRoom.Type.ToString(),
                Capacity = targetRoom.Capacity,
                TimeSlotName = timeSlot.Name
            };
            response.OriginalPlan.Add(originalSlotDto);

            DayOfWeekEnum dayOfWeek = (DayOfWeekEnum)(int)date.DayOfWeek;
            
            var isAcademicBusy = await _db.ScheduleEntries
                .AnyAsync(e => 
                    e.RoomId == request.RoomId && 
                    e.Day == dayOfWeek && 
                    e.TimeSlotId == request.TimeSlotId && 
                    (request.TimetableId == null || e.TimetableId == request.TimetableId));
                    
            var isReserved = await _db.RoomReservations
                .AnyAsync(r => 
                    r.RoomId == request.RoomId && 
                    r.ReservationDate == date && 
                    r.TimeSlotId == request.TimeSlotId && 
                    !r.IsCancelled);

            if (isAcademicBusy || isReserved || !targetRoom.IsActive)
            {
                response.Success = false;
                response.RequiresAlternatives = true;
                
                string conflictReason = isAcademicBusy ? "Room is used by academic timetable" :
                                        isReserved ? "Room is already reserved" : "Room is inactive";
                
                response.Conflicts.Add($"{date:yyyy-MM-dd} ({timeSlot.Name}): {conflictReason}");

                var alternativeFound = false;
                var compatibleTypes = UniversityTimetablingSystem.Domain.Enums.RoomTypeHelper.GetCompatibleRoomTypes(targetRoom.Type);
                var alternativeRooms = await _db.Rooms
                    .Where(r => r.Id != request.RoomId && compatibleTypes.Contains(r.Type) && r.Capacity >= targetRoom.Capacity)
                    .OrderBy(r => r.Capacity)
                    .Take(3)
                    .ToListAsync();

                // 1. Same Time, Alt Room
                foreach(var altRoom in alternativeRooms)
                {
                    var altIsBusy = await _db.ScheduleEntries.AnyAsync(e => e.RoomId == altRoom.Id && e.Day == dayOfWeek && e.TimeSlotId == request.TimeSlotId && (request.TimetableId == null || e.TimetableId == request.TimetableId));
                    var altIsRes = await _db.RoomReservations.AnyAsync(r => r.RoomId == altRoom.Id && r.ReservationDate == date && r.TimeSlotId == request.TimeSlotId && !r.IsCancelled);
                    if(!altIsBusy && !altIsRes)
                    {
                        response.SuggestedPlan.Add(new ReservationSlotDto { RoomId = altRoom.Id, Date = date, TimeSlotId = request.TimeSlotId, RoomCode = altRoom.Code, RoomType = altRoom.Type.ToString(), Capacity = altRoom.Capacity, TimeSlotName = timeSlot.Name, SuggestionReason = $"Suggested alternative room {altRoom.Code} for the same time." });
                        alternativeFound = true; break;
                    }
                }
                
                if(!alternativeFound && timeSlotIndex >= 0)
                {
                    var laterSlots = allTimeSlots.Skip(timeSlotIndex + 1).Take(2).ToList();
                    
                    // 2. Later Time, Same Room
                    foreach(var ls in laterSlots)
                    {
                        var altIsBusy = await _db.ScheduleEntries.AnyAsync(e => e.RoomId == request.RoomId && e.Day == dayOfWeek && e.TimeSlotId == ls.Id && (request.TimetableId == null || e.TimetableId == request.TimetableId));
                        var altIsRes = await _db.RoomReservations.AnyAsync(r => r.RoomId == request.RoomId && r.ReservationDate == date && r.TimeSlotId == ls.Id && !r.IsCancelled);
                        if(!altIsBusy && !altIsRes && targetRoom.IsActive)
                        {
                            response.SuggestedPlan.Add(new ReservationSlotDto { RoomId = request.RoomId, Date = date, TimeSlotId = ls.Id, RoomCode = targetRoom.Code, RoomType = targetRoom.Type.ToString(), Capacity = targetRoom.Capacity, TimeSlotName = ls.Name, SuggestionReason = $"Suggested later time {ls.Name} in the same room." });
                            alternativeFound = true; break;
                        }
                    }
                    
                    // 3. Later Time, Alt Room
                    if(!alternativeFound)
                    {
                        foreach(var ls in laterSlots)
                        {
                            foreach(var altRoom in alternativeRooms)
                            {
                                var altIsBusy = await _db.ScheduleEntries.AnyAsync(e => e.RoomId == altRoom.Id && e.Day == dayOfWeek && e.TimeSlotId == ls.Id && (request.TimetableId == null || e.TimetableId == request.TimetableId));
                                var altIsRes = await _db.RoomReservations.AnyAsync(r => r.RoomId == altRoom.Id && r.ReservationDate == date && r.TimeSlotId == ls.Id && !r.IsCancelled);
                                if(!altIsBusy && !altIsRes)
                                {
                                    response.SuggestedPlan.Add(new ReservationSlotDto { RoomId = altRoom.Id, Date = date, TimeSlotId = ls.Id, RoomCode = altRoom.Code, RoomType = altRoom.Type.ToString(), Capacity = altRoom.Capacity, TimeSlotName = ls.Name, SuggestionReason = $"Suggested alternative room {altRoom.Code} at later time {ls.Name}." });
                                    alternativeFound = true; break;
                                }
                            }
                            if(alternativeFound) break;
                        }
                    }
                }
                
                if(!alternativeFound)
                    response.FailureReasons.Add($"No alternative found for {date:yyyy-MM-dd}.");
            }
            else
            {
                response.SuggestedPlan.Add(originalSlotDto);
            }
        }
        
        if(response.FailureReasons.Any())
        {
            response.Success = false;
            response.RequiresAlternatives = false;
        }
        else if(response.RequiresAlternatives)
        {
            response.Success = false;
        }

        return response;
    }

    public async Task<(bool Success, string Message)> ApplyRecurringAsync(ApplyRecurringRequestVm request, string userId, string userName)
    {
        if(request.Plan == null || !request.Plan.Any()) return (false, "Plan is empty.");

        using var transaction = await _db.Database.BeginTransactionAsync();
        try
        {
            foreach(var slot in request.Plan)
            {
                var dayOfWeek = (DayOfWeekEnum)(int)slot.Date.DayOfWeek;
                var room = await _db.Rooms.FindAsync(slot.RoomId);
                if(room == null || !room.IsActive)
                {
                    await transaction.RollbackAsync();
                    return (false, $"Room {slot.RoomId} is inactive or not found.");
                }

                var isAcademicBusy = await _db.ScheduleEntries.AnyAsync(e => e.RoomId == slot.RoomId && e.Day == dayOfWeek && e.TimeSlotId == slot.TimeSlotId);
                var isReserved = await _db.RoomReservations.AnyAsync(r => r.RoomId == slot.RoomId && r.ReservationDate == slot.Date && r.TimeSlotId == slot.TimeSlotId && !r.IsCancelled);

                if(isAcademicBusy) { await transaction.RollbackAsync(); return (false, $"Slot on {slot.Date:yyyy-MM-dd} is used by academic timetable."); }
                if(isReserved) { await transaction.RollbackAsync(); return (false, $"Slot on {slot.Date:yyyy-MM-dd} is already reserved."); }

                var reservation = new RoomReservation
                {
                    RoomId = slot.RoomId,
                    ReservationDate = slot.Date,
                    TimeSlotId = slot.TimeSlotId,
                    Reason = request.Reason,
                    Notes = request.Notes,
                    ReservedByUserId = userId,
                    ReservedByUserName = userName,
                    CreatedAt = DateTime.UtcNow,
                    IsCancelled = false
                };
                _db.RoomReservations.Add(reservation);
            }
            await _db.SaveChangesAsync();
            await transaction.CommitAsync();

            try
            {
                if (ActivityLog != null)
                    await ActivityLog.LogAsync("Create Recurring", "Rooms", "RoomReservation", null, null, $"Created {request.Plan.Count} recurring reservations. Reason: {request.Reason}");
            } catch { /* ignore */ }

            return (true, "Reservations created successfully.");
        }
        catch (DbUpdateException ex)
        {
            await transaction.RollbackAsync();
            return (false, "A concurrency conflict occurred. One of the slots is already reserved. " + ex.Message);
        }
        catch (Exception ex)
        {
            await transaction.RollbackAsync();
            return (false, "An error occurred while creating reservations. " + ex.Message);
        }
    }

    public async Task<(bool Success, string Message)> UpdateReservationAsync(int id, UpdateReservationDto dto, string userId)
    {
        var res = await _db.RoomReservations.Include(r => r.Room).FirstOrDefaultAsync(r => r.Id == id);
        if (res == null) return (false, "Reservation not found.");
        if (res.IsCancelled) return (false, "Cannot edit a cancelled reservation.");

        var oldReason = res.Reason;
        var oldNotes = res.Notes;

        res.Reason = dto.Reason;
        res.Notes = dto.Notes;
        res.UpdatedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        try
        {
            if (ActivityLog != null)
                await ActivityLog.LogUpdateAsync("Rooms", "RoomReservation", res.Id, $"Room {res.Room?.Code}", $"Updated reservation reason to {dto.Reason}");
        } catch { /* ignore */ }

        return (true, "Reservation updated successfully.");
    }

    public async Task<System.Collections.Generic.List<ReservationListItemVm>> GetReservationsForDateAsync(DateTime date)
    {
        var reservations = await _db.RoomReservations
            .Include(r => r.Room)
            .Include(r => r.TimeSlot)
            .Where(r => r.ReservationDate.Date == date.Date)
            .OrderBy(r => r.TimeSlot.StartTime)
            .AsNoTracking()
            .ToListAsync();

        return reservations.Select(r => new ReservationListItemVm
        {
            Id = r.Id,
            RoomCode = r.Room?.Code ?? "",
            ReservationDate = r.ReservationDate,
            TimeSlotName = r.TimeSlot?.Name ?? "",
            Reason = r.Reason,
            ReasonText = r.Reason.ToString(),
            ReservedByUserName = r.ReservedByUserName ?? "",
            CreatedAt = r.CreatedAt,
            IsCancelled = r.IsCancelled
        }).ToList();
    }

    public async Task<RoomDetailsPanelVm> GetRoomDetailsPanelAsync(int roomId, string utilizationScope, System.DateTime selectedDate, int? semesterId = null, int? selectedTimetableId = null)
    {
        var room = await _db.Rooms.Include(r => r.BuildingRef).AsNoTracking().FirstOrDefaultAsync(r => r.Id == roomId);
        if (room == null) throw new Exception("Room not found");

        var vm = new RoomDetailsPanelVm
        {
            RoomId = room.Id,
            Code = room.Code,
            Name = room.Name,
            Building = room.BuildingRef?.NameEn ?? room.Building ?? "",
            Floor = room.Floor,
            Capacity = room.Capacity,
            Type = room.Type.ToString(),
            IsActive = room.IsActive,
            HasProjector = room.HasProjector,
            HasComputers = room.HasComputers,
            HasWhiteboard = room.HasWhiteboard,
            Notes = room.Notes,
            CurrentScope = utilizationScope,
            SelectedDate = selectedDate
        };

        var entriesQuery = _db.ScheduleEntries.AsNoTracking()
            .Include(e => e.Timetable).ThenInclude(t => t.Program)
            .Include(e => e.Timetable).ThenInclude(t => t.Semester)
            .Include(e => e.Course).ThenInclude(c => c.CoursePrograms).ThenInclude(cp => cp.Program)
            .Include(e => e.Group)
            .Include(e => e.TimetableLabSubgroup)
            .Include(e => e.Instructor)
            .Include(e => e.TimeSlot)
            .Where(e => e.RoomId == roomId);

        if (semesterId.HasValue && utilizationScope != "SelectedTimetable")
            entriesQuery = entriesQuery.Where(e => e.Timetable!.SemesterId == semesterId.Value);

        if (utilizationScope == "SelectedTimetable" && selectedTimetableId.HasValue)
        {
            entriesQuery = entriesQuery.Where(e => e.TimetableId == selectedTimetableId.Value);
        }
        else if (utilizationScope == "ResourceHolding")
        {
            var holdStatuses = UniversityTimetablingSystem.Domain.Enums.TimetableStatusHelper.ResourceHoldingStatuses;
            entriesQuery = entriesQuery.Where(e => holdStatuses.Contains(e.Timetable!.Status) || e.Timetable!.Status == TimetableStatus.Draft);
        }
        else if (utilizationScope == "PublishedOnly")
        {
            entriesQuery = entriesQuery.Where(e => e.Timetable!.Status == TimetableStatus.Published);
        }
        else if (utilizationScope == "GeneratedOnly")
        {
            entriesQuery = entriesQuery.Where(e => e.Timetable!.Status == TimetableStatus.Generated || e.Timetable!.Status == TimetableStatus.Draft);
        }
        else
        {
            // For "All" scope, we don't filter out Draft or Archived to perfectly match the Index view's "All Timetables" reporting logic.
        }

        var entries = await entriesQuery.ToListAsync();

        var slotsCount = Math.Max(1, await _db.TimeSlots.CountAsync(t => t.IsActive));
        int allowedDaysCount = 6;
        int allowedSlotsCount = slotsCount;
        if (utilizationScope == "SelectedTimetable" && selectedTimetableId.HasValue)
        {
            var tt = await _db.Timetables.AsNoTracking().FirstOrDefaultAsync(t => t.Id == selectedTimetableId.Value);
            if (tt != null)
            {
                var ttDays = tt.GetAllowedDaysList();
                if (ttDays.Count > 0) allowedDaysCount = ttDays.Count;
                if (!string.IsNullOrWhiteSpace(tt.AllowedTimeSlotIds))
                {
                    var slots = tt.AllowedTimeSlotIds.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(s => int.TryParse(s, out var i) ? i : 0).Where(i => i > 0).ToList();
                    if (slots.Count > 0) allowedSlotsCount = slots.Count;
                }
            }
        }
        var availableSlotsForScope = allowedDaysCount * allowedSlotsCount;
        var usedDistinctSlots = entries.Select(e => new { e.Day, e.TimeSlotId }).Distinct().Count();
        vm.UtilizationPct = availableSlotsForScope > 0 ? Math.Round(usedDistinctSlots * 100.0 / availableSlotsForScope, 1) : 0;

        var timetables = entries.GroupBy(e => e.TimetableId).Select(g => new TimetableUsageItemVm
        {
            TimetableId = g.Key,
            TimetableName = g.First().Timetable!.Name,
            Status = g.First().Timetable!.Status.ToString(),
            ProgramName = g.First().Timetable!.Program?.NameEn ?? "",
            SemesterName = g.First().Timetable!.Semester?.NameEn ?? "",
            StudyYear = g.First().Timetable!.StudyYear,
            SessionsCount = g.Count(),
            DistinctUsedSlots = g.Select(e => new { e.Day, e.TimeSlotId }).Distinct().Count(),
            HasOverlap = false,
            CanViewTimetable = true
        }).ToList();

        vm.TimetableUsages = timetables;
        vm.ScheduledSessions = entries.Count;

        var programsMap = new Dictionary<string, ProgramUsageItemVm>();
        foreach(var e in entries)
        {
            var progName = e.Timetable?.Program?.NameEn;
            if (string.IsNullOrEmpty(progName) && e.Course?.CoursePrograms != null && e.Course.CoursePrograms.Any())
            {
                progName = e.Course.CoursePrograms.First().Program?.NameEn;
            }
            if (string.IsNullOrEmpty(progName)) progName = "General / Unknown";

            if (!programsMap.ContainsKey(progName))
            {
                programsMap[progName] = new ProgramUsageItemVm { ProgramName = progName, StudyYear = e.Timetable?.StudyYear };
            }
            programsMap[progName].SessionsCount++;
        }
        foreach(var prog in programsMap.Values)
        {
            var progEntries = entries.Where(e => (e.Timetable?.Program?.NameEn ?? (e.Course?.CoursePrograms?.FirstOrDefault()?.Program?.NameEn ?? "General / Unknown")) == prog.ProgramName);
            prog.CoursesCount = progEntries.Select(x => x.CourseId).Distinct().Count();
            prog.GroupsCount = progEntries.Select(x => x.GroupId).Distinct().Count();
            prog.TimetablesCount = progEntries.Select(x => x.TimetableId).Distinct().Count();
        }
        vm.ProgramUsages = programsMap.Values.OrderByDescending(p => p.SessionsCount).ToList();

        vm.SessionUsages = entries.OrderBy(e => e.Day).ThenBy(e => e.TimeSlot?.StartTime).Take(50).Select(e => new SessionUsageItemVm
        {
            CourseCode = e.Course?.Code ?? "",
            CourseName = e.Course?.NameEn ?? "",
            SessionType = e.Course?.PracticalRoomType != null ? "Practical" : "Theory",
            GroupName = e.Group?.Name ?? "",
            InstructorName = e.Instructor?.NameEn ?? "",
            Day = (int)e.Day,
            TimeSlotText = e.TimeSlot?.Name ?? "",
            TimetableName = e.Timetable?.Name ?? "",
            TimetableStatus = e.Timetable?.Status.ToString() ?? ""
        }).ToList();

                var duplicateSlots = entries.GroupBy(e => new { e.Day, e.TimeSlotId }).Where(g => g.Count() > 1).ToList();
        
        var overlapDiagnosis = new RoomOverlapDiagnosisVm
        {
            RoomId = room.Id,
            RoomCode = room.Code,
            TotalOverlappingSlots = duplicateSlots.Count
        };

        if (duplicateSlots.Any())
        {
            var allOverlapEntries = duplicateSlots.SelectMany(g => g).ToList();
            var distinctTimetables = allOverlapEntries.Select(e => e.Timetable!).GroupBy(t => t.Id).Select(g => g.First()).ToList();

            overlapDiagnosis.AffectedTimetablesCount = distinctTimetables.Count;
            overlapDiagnosis.GeneratedTimetablesCount = distinctTimetables.Count(t => t.Status == TimetableStatus.Generated);
            overlapDiagnosis.PublishedTimetablesCount = distinctTimetables.Count(t => t.Status == TimetableStatus.Published);

            foreach (var group in duplicateSlots.OrderBy(g => g.Key.Day).ThenBy(g => g.First().TimeSlot?.StartTime))
            {
                var slotVm = new RoomOverlapSlotVm
                {
                    DayOfWeek = (int)group.Key.Day,
                    TimeSlotLabel = group.First().TimeSlot?.Name ?? "",
                    StartTime = group.First().TimeSlot?.StartTime,
                    EndTime = group.First().TimeSlot?.EndTime,
                    OverlapCount = group.Count(),
                    Entries = group.Select(e => {
                        var isActuallyGenerated = e.Timetable!.Status == TimetableStatus.Draft; // It has entries, so it acts as Generated
                        var effectiveStatus = isActuallyGenerated ? "Generated" : e.Timetable!.Status.ToString();

                        string recAction = "Review timetable";
                        if (effectiveStatus == "Generated") recAction = "Archive old generated timetable";
                        else if (effectiveStatus == "NeedsRevision") recAction = "Review timetable needing revision";
                        else if (effectiveStatus == "Published") recAction = "Keep published, review others";

                        return new RoomOverlapEntryVm
                        {
                            TimetableId = e.TimetableId,
                            TimetableName = e.Timetable!.Name,
                            TimetableStatus = effectiveStatus,
                            CourseCode = e.Course?.Code ?? "",
                            CourseName = e.Course?.NameEn ?? "",
                            DisplayGroupName = e.TimetableLabSubgroupId.HasValue ? (e.TimetableLabSubgroup?.Name ?? "") : (e.Group?.Name ?? ""),
                            MainGroupName = e.TimetableLabSubgroupId.HasValue ? (e.Group?.Name) : null,
                            InstructorName = e.Instructor?.NameEn ?? "TBA",
                            SessionType = e.IsPractical ? (e.Course?.PracticalRoomType?.ToString() ?? "Practical") : "Theory",
                            RecommendedAction = recAction,
                            DetailsUrl = "/Timetables/Details/" + e.TimetableId
                        };
                    }).ToList()
                };
                overlapDiagnosis.Slots.Add(slotVm);
            }
        }
        vm.OverlapDiagnosis = overlapDiagnosis;

        var hasOverlap = duplicateSlots.Any();
        if (hasOverlap)
        {
            var overlapTimetableIds = duplicateSlots.SelectMany(g => g.Select(e => e.TimetableId)).Distinct().ToList();
            foreach(var t in vm.TimetableUsages.Where(x => overlapTimetableIds.Contains(x.TimetableId)))
            {
                t.HasOverlap = true;
            }
            
            var overlapStatuses = entries.Where(e => overlapTimetableIds.Contains(e.TimetableId)).Select(e => e.Timetable!.Status).Distinct().ToList();
            var hasOfficialOverlap = overlapStatuses.Any(s => s == TimetableStatus.Approved || s == TimetableStatus.Published);
            var isSelectedTimetable = utilizationScope == "SelectedTimetable";

            if (isSelectedTimetable || hasOfficialOverlap)
            {
                vm.Status = "Has Conflicts";
                vm.ConflictExplanation = "Real conflicts found in this room. Please resolve them.";
            }
            else
            {
                vm.Status = "Draft/Generated Overlap";
                vm.ConflictExplanation = "This overlap is caused by draft or generated timetable versions. Archive old generated timetables to release rooms.";
            }
        }
        else
        {
            vm.Status = room.IsActive ? "Ready" : "Inactive";
        }

        var filter = new RoomAvailabilityFilterVm
        {
            Date = selectedDate,
            TimetableId = selectedTimetableId
        };
        var fullGrid = await GetAvailabilityGridAsync(filter);
        if (fullGrid != null && fullGrid.Rows != null)
        {
            fullGrid.Rows = fullGrid.Rows.Where(r => r.RoomId == roomId).ToList();
            vm.AvailabilityGrid = fullGrid;
        }
        
        vm.ReservationOptions.RoomId = roomId;
        vm.ReservationOptions.ReservationDate = selectedDate;

        return vm;
    }
}



using System;
using System.Collections.Generic;
using UniversityTimetablingSystem.Domain.Enums;

namespace UniversityTimetablingSystem.Domain.Enums;

public static class RoomTypeHelper
{
    public static string GetNormalizedName(RoomType? type)
    {
        if (!type.HasValue) return "Unknown";
        
        return type.Value switch
        {
            RoomType.LectureHall => "Lecture Hall",
            RoomType.TutorialRoom => "Lecture Hall", // Normalized legacy
            RoomType.Lab => "Lab",
            RoomType.ComputerLab => "Lab", // Normalized legacy
            RoomType.Studio => "Studio",
            RoomType.Auditorium => "Auditorium",
            RoomType.OutOfService => "Out of Service",
            _ => type.Value.ToString()
        };
    }

    public static string GetNormalizedName(string typeStr)
    {
        if (string.IsNullOrWhiteSpace(typeStr)) return "Unknown";
        if (Enum.TryParse<RoomType>(typeStr, true, out var result))
        {
            return GetNormalizedName(result);
        }
        
        // Handle variations for UI matching
        var normalized = typeStr.ToLowerInvariant().Replace(" ", "").Replace("_", "").Replace("-", "");
        return normalized switch
        {
            "0" => "Lecture Hall",
            "1" => "Lecture Hall", // Tutorial Room
            "2" => "Lab",
            "3" => "Lab", // Computer Lab
            "4" => "Studio",
            "5" => "Out of Service",
            "6" => "Auditorium",
            "lecturehall" => "Lecture Hall",
            "tutorialroom" => "Lecture Hall",
            "lab" => "Lab",
            "computerlab" => "Lab",
            "studio" => "Studio",
            "auditorium" => "Auditorium",
            "outofservice" => "Out of Service",
            _ => typeStr
        };
    }

    public static bool AreRoomTypesEquivalent(string requiredTypeStr, RoomType roomType)
    {
        var requiredNormalized = GetNormalizedName(requiredTypeStr);
        var roomNormalized = GetNormalizedName(roomType);
        return string.Equals(requiredNormalized, roomNormalized, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCompatibleRoomType(RoomType requiredType, RoomType actualRoomType, bool isPractical = false)
    {
        if (actualRoomType == RoomType.OutOfService) return false;
        var requiredNormalized = GetNormalizedName(requiredType);
        var actualNormalized = GetNormalizedName(actualRoomType);

        if (actualNormalized == "Unknown") return false;

        if (!isPractical)
        {
            // Theory policy
            if (requiredNormalized == "Lecture Hall")
            {
                return actualNormalized == "Lecture Hall" || actualNormalized == "Auditorium";
            }
            if (requiredNormalized == "Auditorium")
            {
                return actualNormalized == "Auditorium";
            }
        }
        else
        {
            // Practical policy
            if (actualNormalized == "Auditorium") return false;
            
            if (requiredNormalized == "Lab")
            {
                return actualNormalized == "Lab";
            }
            if (requiredNormalized == "Studio")
            {
                return actualNormalized == "Studio";
            }
        }

        return string.Equals(requiredNormalized, actualNormalized, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCompatibleRoomType(string requiredTypeStr, RoomType actualRoomType, bool isPractical = false)
    {
        if (actualRoomType == RoomType.OutOfService) return false;
        var requiredNormalized = GetNormalizedName(requiredTypeStr);
        var actualNormalized = GetNormalizedName(actualRoomType);

        if (actualNormalized == "Unknown") return false;

        if (!isPractical)
        {
            if (string.Equals(requiredNormalized, "Lecture Hall", StringComparison.OrdinalIgnoreCase))
            {
                return actualNormalized == "Lecture Hall" || actualNormalized == "Auditorium";
            }
            if (string.Equals(requiredNormalized, "Auditorium", StringComparison.OrdinalIgnoreCase))
            {
                return actualNormalized == "Auditorium";
            }
        }
        else
        {
            if (actualNormalized == "Auditorium") return false;
        }

        return string.Equals(requiredNormalized, actualNormalized, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsCompatibleRoomType(RoomType requiredType, RoomType actualRoomType, InstructorSessionType sessionType)
    {
        bool isPractical = sessionType == InstructorSessionType.Practical;
        return IsCompatibleRoomType(requiredType, actualRoomType, isPractical);
    }

    public static bool IsCompatibleRoomType(string requiredTypeStr, RoomType actualRoomType, InstructorSessionType sessionType)
    {
        bool isPractical = sessionType == InstructorSessionType.Practical;
        return IsCompatibleRoomType(requiredTypeStr, actualRoomType, isPractical);
    }

    public static List<RoomType> GetCompatibleRoomTypes(RoomType requiredType)
    {
        var allTypes = Enum.GetValues<RoomType>();
        var compatible = new List<RoomType>();
        foreach (var type in allTypes)
        {
            if (IsCompatibleRoomType(requiredType, type))
            {
                compatible.Add(type);
            }
        }
        return compatible;
    }

    public static List<RoomType> GetAllowedRoomTypesList()
    {
        return new List<RoomType>
        {
            RoomType.LectureHall,
            RoomType.Lab,
            RoomType.Studio,
            RoomType.Auditorium
        };
    }

    public static bool IsAllowedForNewInput(RoomType type)
    {
        return GetAllowedRoomTypesList().Contains(type);
    }

    public static bool IsLegacyType(RoomType type)
    {
        return type == RoomType.TutorialRoom || type == RoomType.ComputerLab || type == RoomType.OutOfService;
    }

    public static bool IsSchedulableRoomType(RoomType type)
    {
        return type != RoomType.OutOfService;
    }
}

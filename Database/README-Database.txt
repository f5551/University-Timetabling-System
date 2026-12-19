UNIVERSITY TIMETABLING SYSTEM — DATABASE OVERVIEW
==================================================

DATABASE ARCHITECTURE
---------------------
This solution uses Entity Framework Core 8 with SQL Server.
All schema definitions and incremental migrations are maintained in:
  UniversityTimetablingSystem.Infrastructure/Migrations/

CONFIGURATION
-------------
Provide the database connection string and initial administrator password
via environment variables or a secret store (see `.env.example`):
  - ConnectionStrings__DefaultConnection
  - UTS_ADMIN_PASSWORD

MANUAL SQL SCRIPTS (OPTIONAL REFERENCE)
---------------------------------------
- Database/schema.sql                      : Base SQL Server table definitions
- Database/seed-data.sql                   : Sample academic seed data
- Database/AddCourseGroupsTable.sql        : Legacy upgrade script
- Database/AddMissingCourseSchedulingFields.sql : Legacy upgrade script

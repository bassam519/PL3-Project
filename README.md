# Student Grades Management System

A Windows desktop gradebook written in **F#** with Windows Forms. Teachers keep a class roster, record each student's grades, and see averages, pass/fail results, and class-wide statistics update instantly. Access is role-based: **Admins** edit the roster, **Viewers** read it.

![Running application showing the five sample students, individual averages, and class statistics](sample-roster.jpg)

## Features

- **Roster management**: add, edit, delete, and search students by ID.
- **Automatic results**: per-student average and Pass/Fail label (pass at an average of 50 or higher).
- **Class statistics**: class average, pass/fail counts and rates, highest and lowest single grades, and the top and lowest-average students (ties included).
- **Role-based access**: password-protected Admin accounts with a read-only Viewer mode.
- **Safe storage**: JSON roster saved per Windows user, with locked, atomic writes and automatic recovery from corrupted files.
- **Sample data**: one click loads five demonstration students.
- **Tested**: a 31-check F# Interactive test script covers validation, services, statistics, storage, and access control.

## Requirements

- Windows
- [.NET 10 SDK](https://dotnet.microsoft.com/download) (includes the F# compiler, F# Interactive, and Windows Forms support)

## Build, run, and test

Run these commands from the workspace root in PowerShell.

```powershell
cd .\StudentGradesManagement
dotnet build
dotnet fsi .\Tests.fsx
dotnet run --no-build
```

The test script uses an isolated temporary folder for storage tests and exits with a nonzero status if any check fails.

## Using the gradebook

### First launch and signing in

On the first launch for a Windows profile, the gradebook owner creates the original Admin account:

- a **username** of 3–32 letters, digits, `.`, `_` or `-`
- a **password** of at least 12 characters, entered twice

Complete this setup before giving anyone Viewer access. Afterwards, choose a role:

| Role | What it can do |
| --- | --- |
| **Continue as Admin** | Requires a username and password. Add, edit, delete students, and load sample data. |
| **Continue as Viewer** | No password. Search students, read grades, and view class statistics. Cannot save changes or trigger recovery of a damaged file. |

Use **Switch role** to return to the chooser (Admin always asks for credentials again) and **Exit** to close the app.

### Adding admins

Signed in as the **original Admin**, choose **Add Admin** in the header, then enter a new username and a password of at least 12 characters, twice. The new admin has the same editing rights. Only the original Admin sees this button. Usernames are case-insensitive and must be unique.

A gradebook created before named accounts existed keeps its password: sign in with the username `admin` and that password. This account is the original Admin.

### Managing students

1. **Add**: enter a positive whole-number ID, a name, and one or more grades separated by commas, then choose **Add Student**.
   - Names may contain only letters, spaces, hyphens, and apostrophes, e.g. `Mary-Ann O'Brien`.
   - Grades are numbers from 0 to 100; decimals use a period, e.g. `72.5, 88, 91`.
2. **Edit**: select a row to copy it into the editor, change the name or grades, and choose **Update Student**. The ID is locked while editing. **Clear** resets the fields so you can add another student.
3. **Delete**: select a student, choose **Delete Student**, and confirm. Loading sample data into a populated roster also asks for confirmation.
4. **Read results**: the table shows each average and status (green **Pass**, red **Fail**). Class statistics refresh after every change.
5. **Search**: enter an ID in the search field and press **Enter** or the search button to select the matching row and see the student's details.

## How the grades work

- A student's **average** is the sum of their grades divided by the number of grades. **50 or higher passes.** The table shows two decimals, but classification uses the exact average.
- Each student contributes **one average** to the class average, regardless of how many grades they have. For example, a student with `100` and another with `0, 0, 0` give a class average of `50.00`.
- **Pass rate** and **fail rate** are the student counts divided by the total, times 100. An empty roster has zero counts and rates.
- **Highest/lowest grade** are single marks anywhere in the class. **Top** and **lowest-average students** are ranked by individual averages, and everyone tied at either end is included.

### Sample results

| Students | Class average | Passed | Failed | Pass rate | Fail rate |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 5 | 70.00 | 4 | 1 | 80% | 20% |

Sara has the highest average (95.00) and highest grade (100). Mina has the lowest average (40.00) and lowest grade (35).

## Where data is stored

| File | Location | Contents |
| --- | --- | --- |
| `students.json` | `%LOCALAPPDATA%\StudentGradesManagement\` | The roster: each record has an `Id`, a `Name`, and an ordered `Grades` array. |
| `admins.json` | Same folder | Admin usernames and salted password verifiers (PBKDF2-SHA256, 600,000 iterations). Passwords are never stored. |

The files live outside the build directories, so rebuilding never erases your data. On first use the app starts with an empty roster and creates `students.json` on the first save.

**Saving.** Each change saves the whole roster. The app takes an exclusive lock, checks that the file has not changed since it was loaded, writes a temporary file in the same folder, and then replaces the saved file. If another instance changed the roster, reopen the gradebook to load the latest records before retrying.

**Recovery.** If `students.json` holds invalid JSON or invalid records:

- An **Admin** session preserves the original as `students.corrupt-<GUID>.json`, reports the backup location, and opens an empty roster.
- A **Viewer** session reports the error and leaves the file untouched.
- If the file cannot be read or preserved, editing is disabled for that session.

> **Note:** Admin and Viewer roles are enforced inside the app. Direct access to the JSON files is governed by Windows file permissions.

## Project structure

```
StudentGradesManagement/
├── StudentGradesManagement.fsproj
├── Models.fs
├── Access.fs
├── Validation.fs
├── Persistence.fs
├── StudentService.fs
├── GradeService.fs
├── AdminForm.fs
├── MainForm.fs
├── SignInForm.fs
├── Program.fs
├── Tests.fsx
├── students.json        (sample data)
└── sample-roster.jpg
```

| File | Responsibility |
| --- | --- |
| `StudentGradesManagement.fsproj` | Selects Windows Forms, the `net10.0-windows` target, and the F# compilation order. |
| `Models.fs` | Defines `Student`, `ClassStatistics`, `UserRole`, and the sample roster. |
| `Access.fs` | Admin accounts: first-time setup, sign-in, adding admins, and legacy password upgrade. |
| `Validation.fs` | Parses form input and validates IDs, names, and grades. |
| `Persistence.fs` | Loads, validates, locks, and atomically saves the JSON roster; handles corruption recovery. |
| `StudentService.fs` | Finds, adds, updates, and removes students by ID. |
| `GradeService.fs` | Calculates averages, pass/fail status, class statistics, and ties. |
| `AdminForm.fs` | The **Add Admin** dialog. |
| `MainForm.fs` | The main window: roster table, editor, search, and statistics. |
| `SignInForm.fs` | The role chooser, first-time setup, and Admin sign-in dialog. |
| `Program.fs` | Entry point: chooses the role, opens the main form, and runs the Windows Forms event loop. |
| `Tests.fsx` | F# Interactive test script for validation, services, statistics, storage, and access. |
| `sample-roster.jpg` | Screenshot of the running app with the sample roster loaded. |

## Functional programming in the project

`Student` is an immutable record (`Id: int`, `Name: string`, `Grades: float list`) and the roster is a `Student list`. The form passes the current roster to a service and adopts the returned list when the operation succeeds, so earlier lists still represent earlier states.

- `List.map` replaces the edited record while preserving the others; `List.filter` keeps the survivors of a deletion.
- The grade parser uses `List.fold` to accumulate grades in order or carry a validation error.
- Statistics are built from small functions joined with pipelines (`|>`) and composition (`>>`).
- `List.collect` gathers every grade for the extrema, and `List.averageBy` computes the mean across students.

| Functions | What they demonstrate |
| --- | --- |
| `parseStudent` | Parses text into a typed record; a `Result` carries the validated student or a message for the form. |
| `addStudent`, `updateStudent`, `removeStudent` | Return a new roster or an error. Updates preserve the selected ID. |
| `findStudent` | `List.tryFind` returns `Some student` or `None`; pattern matching makes the missing case explicit. |
| `calculateAverage`, `getStudentStatus` | Convert grades to a mean and apply the passing threshold. |
| `calculateClassAverage`, `calculatePassRate`, `calculateFailRate` | Aggregate per-student results and handle an empty class. |
| `getHighestGrade`, `getLowestGrade` | Return options, so an empty class differs from a lowest grade of zero. |
| `getTopStudents`, `getLowestAverageStudents` | Return lists so ties can include several students. |
| `calculateClassStatistics` | Returns one immutable record that refreshes the whole statistics section. |

## Grading rubric

| Requirement | Marks | Implementation |
| --- | ---: | --- |
| Store student data | 1 | `Models.fs` defines the records; `Persistence.fs` saves and restores the roster. |
| Add a student | 1 | `Validation.fs` checks inputs; `addStudent` rejects duplicate IDs. |
| Edit a student | 1 | Table selection fills the editor; `updateStudent` replaces the record for the selected ID. |
| Remove a student | 1 | The form asks for confirmation; `removeStudent` returns the remaining roster. |
| Individual average and pass/fail | 2 | `GradeService.fs` calculates both; the read-only grid displays them. |
| Class statistics | 2 | `calculateClassStatistics` supplies counts, class average, and pass/fail percentages. |
| Highest and lowest grades and averages | 2 | `GradeService.fs` finds grade extrema and all students tied for highest or lowest average. |

## Verification

The Release configuration built with .NET SDK 10.0.400 on Windows with zero warnings and errors, and all 31 tests passed. They cover Admin authentication, adding admins, upgrading the single-password setup, read-only Viewer access, the storage path, first save, CRUD, validation, statistics, JSON round trips, corruption recovery, stale edits, and failed writes.

In the running application, searching for ID 4 selected Mina and filled the editor. Updating her grades to `95, 95` changed the class average to 81.00 and the pass rate to 100%, and the register showed Sara and Mina tied for the highest average. Reopening the application restored all five students. Searching for ID 999 displayed the missing-student message.

#load "Models.fs"
#load "Access.fs"
#load "Validation.fs"
#load "StudentService.fs"
#load "GradeService.fs"
#load "Persistence.fs"

open System
open System.Globalization
open System.IO
open StudentGradesManagement
open StudentService
open GradeService

let student id name grades : Student = { Id = id; Name = name; Grades = grades }

let equal expected actual =
    if expected <> actual then failwithf "Expected %A, got %A." expected actual

let closeTo expected actual =
    if not (Double.IsFinite actual) || abs (expected - actual) > 1e-9 then
        failwithf "Expected %g, got %g." expected actual

let expectOk = function
    | Ok value -> value
    | Error message -> failwithf "Unexpected error: %s" message

let expectError = function
    | Error message when not (String.IsNullOrWhiteSpace message) -> ()
    | other -> failwithf "Expected a validation message, got %A." other

let test name action =
    try
        action ()
        printfn "PASS  %s" name
        true
    with error ->
        eprintfn "FAIL  %s\n      %s" name error.Message
        false

let ahmed = student 1 "Ahmed" [85.; 90.; 80.]
let sara = student 3 "Sara" [95.; 100.; 90.]
let ids (students: Student list) = students |> List.map (fun item -> item.Id) |> List.sort

let withStore check =
    let folder = Directory.CreateTempSubdirectory("student-grades-test-")
    try
        check (Path.Combine(folder.FullName, "students.json"))
    finally
        folder.Delete(true)

let readRoster path =
    let students, warning = Persistence.load Admin path |> expectOk
    equal None warning
    students

let results = [
    test "Admin setup requires a username and password and cannot replace existing credentials" (fun () ->
        withStore (fun roster ->
            File.WriteAllText(roster, "existing data")
            let path = Path.Combine(Path.GetDirectoryName roster, "admins.json")
            let owner : AdminSession = { Username = "owner"; IsOwner = true }
            Access.isConfigured path |> equal (Ok false)
            Access.createAdmin path "owner" "short" |> expectError
            Access.createAdmin path "x" "my first test password" |> expectError
            Access.signInAdmin path "owner" "unconfigured" |> expectError
            Access.createAdmin path "owner" "my first test password" |> equal (Ok owner)
            Access.isConfigured path |> equal (Ok true)
            Access.createAdmin path "other" "a different test password" |> expectError
            Access.signInAdmin path "owner" "a different test password" |> expectError
            Access.signInAdmin path "nobody" "my first test password" |> expectError
            Access.signInAdmin path "OWNER" "my first test password" |> equal (Ok owner)
            File.WriteAllText(path, "damaged")
            Access.signInAdmin path "owner" "my first test password" |> expectError
            equal "existing data" (File.ReadAllText roster)))

    test "Only the signed-in original admin can add admins, who can then sign in" (fun () ->
        withStore (fun roster ->
            let path = Path.Combine(Path.GetDirectoryName roster, "admins.json")
            let owner = Access.createAdmin path "owner" "my first test password" |> expectOk
            Access.addAdmin path owner "teacher" "short" |> expectError
            Access.addAdmin path owner "Owner" "another test password" |> expectError
            Access.addAdmin path owner "teacher" "the teacher password" |> expectOk
            Access.addAdmin path owner "teacher" "the teacher password" |> expectError
            let teacher = Access.signInAdmin path "teacher" "the teacher password" |> expectOk
            equal ({ Username = "teacher"; IsOwner = false } : AdminSession) teacher
            Access.addAdmin path teacher "intruder" "the intruder password" |> expectError
            Access.addAdmin path { owner with IsOwner = false } "intruder" "the intruder password" |> expectError
            Access.signInAdmin path "owner" "my first test password" |> equal (Ok owner)
            Access.listAdmins path |> equal (Ok ["owner"; "teacher"])))

    test "A gradebook set up with the old single password keeps working and can add admins" (fun () ->
        withStore (fun roster ->
            let folder = Path.GetDirectoryName roster
            let path = Path.Combine(folder, "admins.json")
            let salt = Security.Cryptography.RandomNumberGenerator.GetBytes 16
            let verifier = Security.Cryptography.Rfc2898DeriveBytes.Pbkdf2("the old test password", salt, 600_000,
                                                                          Security.Cryptography.HashAlgorithmName.SHA256, 32)
            File.WriteAllBytes(Path.Combine(folder, "admin.credential"), Array.append salt verifier)
            Access.isConfigured path |> equal (Ok true)
            Access.usesLegacyCredential path |> equal (Ok true)
            Access.createAdmin path "owner" "my first test password" |> expectError
            let owner = Access.signInAdmin path Access.legacyUsername "the old test password" |> expectOk
            equal true owner.IsOwner
            Access.addAdmin path owner "teacher" "the teacher password" |> expectOk
            Access.usesLegacyCredential path |> equal (Ok false)
            Access.signInAdmin path Access.legacyUsername "the old test password" |> equal (Ok owner)
            Access.signInAdmin path "teacher" "the teacher password" |> expectOk |> ignore))

    test "Viewer reads grades and statistics but cannot create or modify the roster" (fun () ->
        withStore (fun path ->
            Persistence.load Viewer path |> equal (Ok ([], None))
            Persistence.save Viewer path [] [ahmed] |> expectError
            equal false (File.Exists path)
            Persistence.save Admin path [] [ahmed] |> expectOk
            let original = File.ReadAllBytes path
            let students, _ = Persistence.load Viewer path |> expectOk
            equal [ahmed] students
            equal 1 (calculateClassStatistics students).TotalStudents
            for change in [[ahmed; sara]; [{ ahmed with Grades = [0.] }]; []; SampleData.students] do
                Persistence.save Viewer path students change |> expectError
            equal original (File.ReadAllBytes path)))

    test "Viewer cannot trigger recovery or rename a damaged roster" (fun () ->
        withStore (fun path ->
            File.WriteAllText(path, "{truncated")
            Persistence.load Viewer path |> expectError
            equal "{truncated" (File.ReadAllText path)
            equal [|path|] (Directory.GetFiles(Path.GetDirectoryName path))))

    test "Add and find a valid student" (fun () ->
        let parsed = Validation.parseStudent "1" "Ahmed" "85, 90, 80" |> expectOk
        equal ahmed parsed
        let roster = addStudent parsed [] |> expectOk
        equal [ahmed] roster
        equal (Some ahmed) (findStudent 1 roster)
        equal None (findStudent 99 roster))

    test "A duplicate ID is rejected even with different details" (fun () ->
        addStudent (student 1 "Different name" [10.]) [ahmed] |> expectError)

    test "Editing replaces only the selected student's details" (fun () ->
        let original = [ahmed; sara]
        let edited = { ahmed with Name = "Ahmed Ali"; Grades = [50.; 75.] }
        let updated = updateStudent edited original |> expectOk
        equal [1; 3] (ids updated)
        equal (Some edited) (findStudent 1 updated)
        equal (Some sara) (findStudent 3 updated)
        equal (Some ahmed) (findStudent 1 original))

    test "Removing a student preserves the other records" (fun () ->
        removeStudent 1 [ahmed; sara] |> expectOk |> equal [sara])

    test "Editing or removing a missing student returns an error" (fun () ->
        updateStudent ahmed [sara] |> expectError
        removeStudent 1 [sara] |> expectError)

    test "IDs must be positive integers and names must contain only letters" (fun () ->
        Validation.parseId " 0002 " |> expectOk |> equal 2
        for id in [""; "0"; "-1"; "2.5"; "x"; "2147483648"] do
            Validation.parseId id |> expectError
            Validation.parseStudent id "Alex" "75" |> expectError
        for name in [""; "   "; "123"; "Alex2"; "Sara!"; "Ali_Hassan"; "-Mina"; "Mina-"; "Ahmed@school"] do
            Validation.parseStudent "2" name "75" |> expectError
        for name in ["Alex"; "  Mary-Ann O'Brien  "; "Ahmed Ali"; "أحمد"; "José"] do
            Validation.parseStudent "2" name "75" |> expectOk |> fun s -> equal (name.Trim()) s.Name)

    test "Every comma-separated grade must be a finite number from 0 to 100" (fun () ->
        for grades in [""; " "; "80,,90"; "80,"; "abc"; "80, x"; "-0.1"; "100.01"; "NaN"; "Infinity"] do
            Validation.parseStudent "2" "Alex" grades |> expectError)

    test "An empty grade entry gets a specific validation message" (fun () ->
        for grades in [",85"; "80,,90"; "80,  ,90"; "80,"] do
            match Validation.parseStudent "2" "Alex" grades with
            | Error message when message.Contains("empty", StringComparison.OrdinalIgnoreCase) -> ()
            | other -> failwithf "Expected an empty-entry message for %A, got %A." grades other)

    test "Decimal grades and range endpoints work with a comma-decimal system locale" (fun () ->
        let originalCulture = CultureInfo.CurrentCulture
        try
            CultureInfo.CurrentCulture <- CultureInfo.GetCultureInfo("fr-FR")
            let parsed = Validation.parseStudent "2" "Alex" "0, 90.5, 100" |> expectOk
            equal [0.; 90.5; 100.] parsed.Grades
        finally
            CultureInfo.CurrentCulture <- originalCulture)

    test "Typed add and update operations also reject invalid grades" (fun () ->
        for grades in [[]; [-1.]; [101.]; [Double.NaN]; [Double.PositiveInfinity]] do
            let invalid = { ahmed with Grades = grades }
            addStudent invalid [] |> expectError
            updateStudent invalid [ahmed] |> expectError)

    test "Individual average and status use the unrounded 50-point threshold" (fun () ->
        calculateAverage ahmed.Grades |> closeTo 85.
        getStudentStatus (student 1 "At threshold" [40.; 60.]) |> equal "Pass"
        getStudentStatus (student 2 "Below threshold" [49.999]) |> equal "Fail")

    test "Decimal grades averaging exactly 50 pass" (fun () ->
        let boundary = student 1 "At threshold" [28.7; 99.6; 21.7]
        let below = student 2 "Below threshold" [Double.BitDecrement(50.0)]
        getStudentStatus boundary |> equal "Pass"
        getStudentStatus (student 3 "Five decimals" [6.8; 59.8; 69.6; 93.1; 20.7]) |> equal "Pass"
        getStudentStatus below |> equal "Fail"
        let stats = calculateClassStatistics [boundary; below]
        equal (1, 1) (stats.PassedStudents, stats.FailedStudents)
        equal [1] (ids stats.TopStudents)
        equal [2] (ids stats.LowestAverageStudents))

    test "Class average gives each student equal weight" (fun () ->
        let roster = [student 1 "One grade" [100.]; student 2 "Three grades" [0.; 0.; 0.]]
        let stats = calculateClassStatistics roster
        closeTo 50. stats.ClassAverage
        closeTo 50. stats.PassRate
        closeTo 50. stats.FailRate)

    test "Empty class has zero counts and rates, and no extrema" (fun () ->
        let stats = calculateClassStatistics []
        equal (0, 0, 0) (stats.TotalStudents, stats.PassedStudents, stats.FailedStudents)
        closeTo 0. stats.ClassAverage
        closeTo 0. stats.PassRate
        closeTo 0. stats.FailRate
        equal (None, None) (stats.HighestGrade, stats.LowestGrade)
        equal ([], []) (stats.TopStudents, stats.LowestAverageStudents))

    test "All students tied at the top and bottom appear" (fun () ->
        let roster = [
            student 1 "First" [80.; 100.]
            student 2 "Second" [90.]
            student 3 "Third" [10.; 30.]
            student 4 "Fourth" [20.]
        ]
        let stats = calculateClassStatistics roster
        equal [1; 2] (ids stats.TopStudents)
        equal [3; 4] (ids stats.LowestAverageStudents))

    test "Individual class queries agree with the statistics shown in the form" (fun () ->
        for roster in [[]; [ahmed]; SampleData.students] do
            let stats = calculateClassStatistics roster
            closeTo stats.ClassAverage (calculateClassAverage roster)
            closeTo stats.PassRate (calculatePassRate roster)
            closeTo stats.FailRate (calculateFailRate roster)
            equal stats.HighestGrade (getHighestGrade roster)
            equal stats.LowestGrade (getLowestGrade roster)
            equal stats.TopStudents (getTopStudents roster)
            equal stats.LowestAverageStudents (getLowestAverageStudents roster))

    test "Equal decimal averages share both rankings" (fun () ->
        let roster = [student 1 "Two grades" [0.1; 0.2]; student 2 "One grade" [0.15]]
        let stats = calculateClassStatistics roster
        equal [1; 2] (ids stats.TopStudents)
        equal [1; 2] (ids stats.LowestAverageStudents))

    test "Sample roster matches the five specified student records" (fun () ->
        let expected = [
            ahmed
            student 2 "Mohamed" [70.; 75.; 65.]
            sara
            student 4 "Mina" [40.; 35.; 45.]
            student 5 "Mariam" [60.; 55.; 65.]
        ]
        SampleData.students |> List.sortBy (fun item -> item.Id) |> equal expected)

    test "Sample class matches all ten expected statistics" (fun () ->
        let stats = calculateClassStatistics SampleData.students
        equal (5, 4, 1) (stats.TotalStudents, stats.PassedStudents, stats.FailedStudents)
        closeTo 70. stats.ClassAverage
        closeTo 80. stats.PassRate
        closeTo 20. stats.FailRate
        equal (Some 100., Some 35.) (stats.HighestGrade, stats.LowestGrade)
        equal ["Sara"] (stats.TopStudents |> List.map (fun item -> item.Name))
        equal ["Mina"] (stats.LowestAverageStudents |> List.map (fun item -> item.Name)))

    test "The register uses local application data and creates its JSON file on first save" (fun () ->
        let local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        equal (Path.Combine(local, "StudentGradesManagement", "students.json")) (Persistence.defaultPath ())
        withStore (fun tempPath ->
            let folder = Path.Combine(Path.GetDirectoryName tempPath, "StudentGradesManagement")
            let path = Path.Combine(folder, "students.json")
            equal false (Directory.Exists folder)
            equal [] (readRoster path)
            equal true (Directory.Exists folder)
            equal false (File.Exists path)
            Persistence.save Admin path [] [ahmed; sara] |> expectOk
            let saved = File.ReadAllBytes path
            let lastWrite = File.GetLastWriteTimeUtc path
            equal [ahmed; sara] (readRoster path)
            equal saved (File.ReadAllBytes path)
            equal lastWrite (File.GetLastWriteTimeUtc path)))

    test "A missing roster starts empty and persisted edits survive reopening" (fun () ->
        withStore (fun path ->
            equal [] (readRoster path)
            let saveAndReopen previous operation =
                let updated = operation previous |> expectOk
                Persistence.save Admin path previous updated |> expectOk
                readRoster path

            let first = saveAndReopen [] (addStudent ahmed)
            equal [ahmed] first
            let second = saveAndReopen first (addStudent sara)
            equal [ahmed; sara] second
            let edited = student 1 "أحمد O'Ali" [0.; 73.45; 100.]
            let updated = saveAndReopen second (updateStudent edited)
            equal [edited; sara] updated
            equal (Some edited) (findStudent 1 updated)
            let remaining = saveAndReopen updated (removeStudent 1)
            equal [sara] remaining
            equal None (findStudent 1 remaining)
            equal (calculateClassStatistics [sara]) (calculateClassStatistics remaining)
            saveAndReopen remaining (removeStudent 3) |> equal []))

    test "A stale edit cannot replace another session's saved roster" (fun () ->
        withStore (fun path ->
            Persistence.save Admin path [] [ahmed] |> expectOk
            let original = readRoster path
            Persistence.save Admin path original [ahmed; sara] |> expectOk
            let saved = File.ReadAllBytes path
            Persistence.save Admin path original [] |> expectError
            equal saved (File.ReadAllBytes path)
            equal [ahmed; sara] (readRoster path)))

    test "Invalid records and duplicate IDs cannot replace the saved file" (fun () ->
        withStore (fun path ->
            Persistence.save Admin path [] [ahmed] |> expectOk
            let saved = File.ReadAllBytes path
            for invalid in [[ahmed; ahmed]; [student 0 "Alex" [90.]]; [student 3 "  " [90.]]
                            [student 3 "Alex" []]; [student 3 "Alex" [Double.NaN]]] do
                Persistence.save Admin path [ahmed] invalid |> expectError
                equal saved (File.ReadAllBytes path)
            equal [ahmed] (readRoster path)))

    test "A locked roster causes a load or save error and retains its contents" (fun () ->
        withStore (fun path ->
            Persistence.save Admin path [] [ahmed] |> expectOk
            let saved = File.ReadAllBytes path
            do
                use locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None)
                Persistence.load Admin path |> expectError
                Persistence.save Admin path [ahmed] [sara] |> expectError
            if OperatingSystem.IsWindows() then
                // This sharing mode permits reads but refuses file replacement on Windows.
                use reader = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read)
                equal [ahmed] (readRoster path)
                Persistence.save Admin path [ahmed] [sara] |> expectError
            equal saved (File.ReadAllBytes path)
            equal [ahmed] (readRoster path)))

    test "Invalid JSON and invalid stored records are backed up before recovery" (fun () ->
        let valid = """{"Id":1,"Name":"Alex","Grades":[85]}"""
        let invalidFiles =
            [ "{"
              "null"
              "{}"
              "[null]"
              "[" + valid + "," + valid + "]"
              """[{"Id":2,"Name":"Alex"}]"""
              """[{"Id":2,"Name":"Alex","Grades":null}]"""
              """[{"Id":2,"Name":"Alex","Grades":["bad"]}]"""
              """[{"Id":2,"Name":"Alex","Grades":[]}]"""
              """[{"Id":2,"Name":"  ","Grades":[75]}]"""
              "[" + valid + """,{"Id":2,"Name":"Alex","Grades":[101]}]""" ]
        for contents in invalidFiles do
            withStore (fun path ->
                File.WriteAllText(path, contents)
                let recovered, warning = Persistence.load Admin path |> expectOk
                equal [] recovered
                match warning with
                | Some message when not (String.IsNullOrWhiteSpace message) -> ()
                | _ -> failwithf "Missing recovery warning for %s" contents
                Persistence.save Admin path recovered [sara] |> expectOk
                equal [sara] (readRoster path)
                let backups = Directory.EnumerateFiles(Path.GetDirectoryName path)
                if not (backups |> Seq.exists (fun file -> file <> path && File.ReadAllText file = contents)) then
                    failwith "The original damaged file was not preserved."))

    test "A save detects a roster damaged since the last load" (fun () ->
        withStore (fun path ->
            Persistence.save Admin path [] [ahmed] |> expectOk
            let original = readRoster path
            File.WriteAllText(path, "{truncated")
            Persistence.save Admin path original [sara] |> expectError
            equal "{truncated" (File.ReadAllText path)))
]

let passed = results |> List.filter id |> List.length
printfn "\n%d/%d tests passed." passed results.Length
if passed <> results.Length then exit 1

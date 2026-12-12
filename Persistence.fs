namespace StudentGradesManagement

open System
open System.IO
open System.Text.Json
open System.Text.Json.Serialization

module Persistence =
    let defaultPath () =
        let local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)
        // An unavailable profile must never turn the register path into a relative path.
        if String.IsNullOrEmpty local then String.Empty
        else Path.Combine(local, "StudentGradesManagement", "students.json")

    let private options =
        JsonSerializerOptions(WriteIndented = true, RespectRequiredConstructorParameters = true,
                              AllowDuplicateProperties = false, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)

    let private validateRoster (students: Student list) =
        let rec check seen = function
            | [] -> Ok students
            | student :: _ when obj.ReferenceEquals(student, null) -> Error "A student record is empty."
            | student :: _ when obj.ReferenceEquals(student.Grades, null) -> Error $"Student ID {student.Id} has no grades."
            | student :: _ when Set.contains student.Id seen -> Error $"Student ID {student.Id} appears more than once."
            | student :: rest ->
                match Validation.validateStudent student with
                | Error message -> Error $"Student ID {student.Id} is invalid. {message}"
                | Ok _ -> check (Set.add student.Id seen) rest

        if obj.ReferenceEquals(students, null) then Error "The register must contain an array of students."
        else check Set.empty students

    // A missing file is an empty register. Only malformed data is eligible for recovery.
    let private readRoster (path: string) =
        try
            use stream = File.OpenRead path
            JsonSerializer.Deserialize<Student list>(stream, options) |> validateRoster
        with
        | :? FileNotFoundException | :? DirectoryNotFoundException -> Ok []
        | :? JsonException as error -> Error $"The file contains invalid student data. {error.Message}"

    let private withPath operation (path: string) action =
        try
            action (Path.GetFullPath path)
        with
        | :? IOException as error ->
            Error $"Could not {operation} the register at {path}. Check that the file is available, then try again. {error.Message}"
        | :? UnauthorizedAccessException as error ->
            Error $"Could not {operation} the register at {path}. Check your folder permissions. {error.Message}"
        | :? ArgumentException when String.IsNullOrEmpty path -> Error "The local application data folder is unavailable."
        | :? ArgumentException as error -> Error $"The register path is invalid. {error.Message}"
        | :? NotSupportedException as error -> Error $"The register path is unsupported. {error.Message}"

    let private withLock operation path action =
        withPath operation path (fun fullPath ->
            Directory.CreateDirectory(Path.GetDirectoryName fullPath) |> ignore
            use guard = new FileStream(fullPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                                       FileShare.None, 1, FileOptions.DeleteOnClose)
            action fullPath)

    let private loadForAdmin path =
        withLock "load" path (fun fullPath ->
            match readRoster fullPath with
            | Ok students -> Ok (students, None)
            | Error reason ->
                let name = Path.GetFileNameWithoutExtension fullPath
                let backup = Path.Combine(Path.GetDirectoryName fullPath, $"{name}.corrupt-{Guid.NewGuid():N}.json")
                File.Move(fullPath, backup)
                Ok ([], Some $"{reason}\n\nThe original file was preserved at {backup}. The register will start empty."))

    let load role path =
        match role with
        | Admin -> loadForAdmin path
        | Viewer ->
            withPath "load" path (fun fullPath ->
                readRoster fullPath |> Result.map (fun students -> students, None))

    let private writeRoster (path: string) (students: Student list) =
        let temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp"
        try
            do
                use stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                JsonSerializer.Serialize(stream, students, options)
                stream.Flush(true)
            File.Move(temp, path, true)
            Ok ()
        finally
            if File.Exists temp then File.Delete temp

    let private saveChanges path expected updated =
        validateRoster updated |> Result.bind (fun valid ->
            withLock "save" path (fun fullPath ->
                match readRoster fullPath with
                | Error reason -> Error $"{reason}\n\nReopen the application to recover the saved file."
                | Ok current when current <> expected ->
                    Error "The saved register has changed. Reopen the application to load the latest records before editing."
                | Ok _ -> writeRoster fullPath valid))

    let save role path expected updated =
        match role with
        | Admin -> saveChanges path expected updated
        | Viewer -> Error "Viewer access is read-only. Sign in as Admin to change the roster."

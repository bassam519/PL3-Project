namespace StudentGradesManagement

open System
open System.Globalization

module Validation =
    let private invalidId = "Enter a positive whole number for the student ID."
    let private emptyGrades = "Enter at least one grade."

    let parseId (text: string) =
        match Int32.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture) with
        | true, id when id > 0 -> Ok id
        | _ -> Error invalidId

    // Letters from any alphabet, with spaces, hyphens, and apostrophes between words, e.g. "Mary-Ann O'Brien".
    let private isValidName (name: string) =
        let trimmed = name.Trim()
        Char.IsLetter trimmed.[0] && Char.IsLetter trimmed.[trimmed.Length - 1]
        && trimmed |> Seq.forall (fun c -> Char.IsLetter c || c = ' ' || c = '-' || c = '\'')

    let validateStudent (student: Student) =
        let isValidGrade grade =
            Double.IsFinite grade && grade >= 0.0 && grade <= 100.0

        if student.Id <= 0 then
            Error invalidId
        elif String.IsNullOrWhiteSpace student.Name then
            Error "Enter a student name."
        elif not (isValidName student.Name) then
            Error "A student name may contain only letters, spaces, hyphens, and apostrophes."
        elif List.isEmpty student.Grades then
            Error emptyGrades
        elif not (List.forall isValidGrade student.Grades) then
            Error "Every grade must be a finite number between 0 and 100."
        else
            Ok { student with Name = student.Name.Trim() }

    let private parseGrades (text: string) =
        if String.IsNullOrWhiteSpace text then
            Error emptyGrades
        else
            // Prepend during the fold, then reverse once to keep the order entered.
            let readGrade result (token: string) =
                result |> Result.bind (fun grades ->
                    if String.IsNullOrWhiteSpace token then
                        Error "A grade entry is empty. Enter a number for every grade or remove the extra comma."
                    else
                        match Double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture) with
                        | true, grade -> Ok (grade :: grades)
                        | _ -> Error "Enter numeric grades separated by commas, for example 80, 90, 75.5.")

            text.Split(',')
            |> Array.toList
            |> List.fold readGrade (Ok [])
            |> Result.map List.rev

    let parseStudent idText name gradesText =
        parseId idText
        |> Result.bind (fun id ->
            parseGrades gradesText
            |> Result.bind (fun grades -> validateStudent { Id = id; Name = name; Grades = grades }))

namespace StudentGradesManagement

module GradeService =
    let private averageBy (value: 'a -> float) items =
        match items with
        | [] -> 0.0
        | _ -> List.averageBy value items

    // Ordinary decimal marks can be averaged exactly in base ten. Keep the float
    // calculation for values that would lose precision when converted to decimal.
    let private decimalMark grade =
        if grade >= 0.0 && grade <= 100.0 then
            let value = decimal grade
            if float value = grade then Some value else None
        else
            None

    let calculateAverage grades =
        match grades with
        | [] -> 0.0
        | _ ->
            let decimals = List.choose decimalMark grades
            if List.length decimals = List.length grades then
                decimals |> List.average |> float
            else
                List.average grades

    let private studentAverage student = calculateAverage student.Grades
    let private isPassing average = average >= 50.0

    let getStudentStatus student =
        if isPassing (studentAverage student) then "Pass" else "Fail"

    // Each student contributes one average, regardless of the number of grades.
    let calculateClassAverage students = averageBy studentAverage students

    let private percentage count total =
        if total = 0 then 0.0 else 100.0 * float count / float total

    let private rateFor predicate students =
        let count = students |> List.filter (studentAverage >> predicate) |> List.length
        percentage count (List.length students)

    let calculatePassRate students = rateFor isPassing students
    let calculateFailRate students = rateFor (isPassing >> not) students

    let private allGrades students = students |> List.collect (fun student -> student.Grades)

    let private tryExtreme choose grades =
        match grades with
        | [] -> None
        | _ -> Some (choose grades)

    let getHighestGrade students = allGrades students |> tryExtreme List.max
    let getLowestGrade students = allGrades students |> tryExtreme List.min

    let private withAverages students =
        students |> List.map (fun student -> student, studentAverage student)

    let private studentsAtExtreme choose scored =
        match scored with
        | [] -> []
        | _ ->
            let _, target = choose snd scored
            scored |> List.filter (fun (_, average) -> average = target) |> List.map fst

    let getTopStudents students = withAverages students |> studentsAtExtreme List.maxBy
    let getLowestAverageStudents students = withAverages students |> studentsAtExtreme List.minBy

    let calculateClassStatistics students =
        let scored = withAverages students
        let grades = allGrades students
        let total = List.length scored
        let passed = scored |> List.filter (snd >> isPassing) |> List.length
        let failed = total - passed

        { TotalStudents = total
          ClassAverage = averageBy snd scored
          PassedStudents = passed
          FailedStudents = failed
          PassRate = percentage passed total
          FailRate = percentage failed total
          HighestGrade = tryExtreme List.max grades
          LowestGrade = tryExtreme List.min grades
          TopStudents = studentsAtExtreme List.maxBy scored
          LowestAverageStudents = studentsAtExtreme List.minBy scored }

namespace StudentGradesManagement

module StudentService =
    let findStudent id students =
        students |> List.tryFind (fun student -> student.Id = id)

    let addStudent student students =
        Validation.validateStudent student
        |> Result.bind (fun validated ->
            match findStudent validated.Id students with
            | Some _ -> Error $"Student ID {validated.Id} is already in use."
            | None -> Ok (students @ [ validated ]))

    let updateStudent student students =
        Validation.validateStudent student
        |> Result.bind (fun validated ->
            match findStudent validated.Id students with
            | None -> Error $"Student ID {validated.Id} was not found."
            | Some _ ->
                students
                |> List.map (fun current -> if current.Id = validated.Id then validated else current)
                |> Ok)

    let removeStudent id students =
        match findStudent id students with
        | None -> Error $"Student ID {id} was not found."
        | Some _ -> students |> List.filter (fun student -> student.Id <> id) |> Ok

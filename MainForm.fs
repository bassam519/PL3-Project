namespace StudentGradesManagement

open System
open System.Drawing
open System.Globalization
open System.Windows.Forms

module MainForm =
    let private navy = Color.FromArgb(28, 52, 86)
    let private ink = Color.FromArgb(35, 49, 66)
    let private canvas = Color.FromArgb(241, 245, 249)
    let private line = Color.FromArgb(215, 224, 234)
    let private green = Color.FromArgb(23, 103, 66)
    let private red = Color.FromArgb(163, 45, 54)
    let private invariant = CultureInfo.InvariantCulture

    let private fixedSize value = SizeType.Absolute, value
    let private percent value = SizeType.Percent, value

    let private layout columns rows =
        let table = new TableLayoutPanel(Dock = DockStyle.Fill, Margin = Padding.Empty,
                                         ColumnCount = List.length columns, RowCount = List.length rows)
        for kind, size in columns do
            table.ColumnStyles.Add(new ColumnStyle(kind, size)) |> ignore
        for kind, size in rows do
            table.RowStyles.Add(new RowStyle(kind, size)) |> ignore
        table

    let private label (text: string) =
        new Label(Text = text, Dock = DockStyle.Fill, Margin = Padding.Empty, ForeColor = ink,
                  TextAlign = ContentAlignment.MiddleLeft, UseMnemonic = false)

    let private sectionTitle text =
        let title = label text
        title.Font <- new Font("Segoe UI", 12.0f, FontStyle.Bold)
        title.ForeColor <- navy
        title

    let private button text foreground background =
        let control = new Button(Text = text, ForeColor = foreground, BackColor = background,
                                 FlatStyle = FlatStyle.Flat, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                                 Padding = Padding(10, 1, 10, 1), Margin = Padding(0, 0, 8, 0),
                                 Cursor = Cursors.Hand, UseVisualStyleBackColor = false)
        control.FlatAppearance.BorderColor <- line
        control

    let private input name caption =
        new TextBox(Name = name, AccessibleName = caption, Dock = DockStyle.Fill,
                    Margin = Padding(0, 0, 12, 0))

    let private decimalText (number: float) = number.ToString("F2", invariant)
    let private gradeText (grade: float) = grade.ToString("R", invariant)
    let private gradesText grades = grades |> List.map gradeText |> String.concat ", "

    let private studentGrid () =
        let grid = new DataGridView(Name = "StudentTable", AccessibleName = "Student register",
                                    Dock = DockStyle.Fill, ReadOnly = true, MultiSelect = false,
                                    SelectionMode = DataGridViewSelectionMode.FullRowSelect,
                                    AllowUserToAddRows = false, AllowUserToDeleteRows = false,
                                    AllowUserToResizeRows = false, RowHeadersVisible = false,
                                    AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
                                    BackgroundColor = Color.White, BorderStyle = BorderStyle.None,
                                    CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal,
                                    ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None,
                                    EnableHeadersVisualStyles = false, GridColor = line,
                                    ColumnHeadersHeight = 34, Margin = Padding.Empty, StandardTab = true)
        grid.RowTemplate.Height <- 32
        grid.ColumnHeadersDefaultCellStyle.BackColor <- navy
        grid.ColumnHeadersDefaultCellStyle.ForeColor <- Color.White
        grid.ColumnHeadersDefaultCellStyle.SelectionBackColor <- navy
        grid.ColumnHeadersDefaultCellStyle.SelectionForeColor <- Color.White
        grid.DefaultCellStyle.ForeColor <- ink
        grid.DefaultCellStyle.SelectionBackColor <- Color.FromArgb(217, 232, 248)
        grid.DefaultCellStyle.SelectionForeColor <- navy
        grid.DefaultCellStyle.Padding <- Padding(4, 0, 4, 0)
        grid.AlternatingRowsDefaultCellStyle.BackColor <- Color.FromArgb(247, 249, 252)
        for name, caption, weight in
            [ "Id", "ID", 10.0f; "Name", "Student name", 25.0f; "Grades", "Grades", 35.0f
              "Average", "Average", 16.0f; "Status", "Status", 14.0f ] do
            grid.Columns.Add(new DataGridViewTextBoxColumn(Name = name, HeaderText = caption,
                                 FillWeight = weight, SortMode = DataGridViewColumnSortMode.NotSortable)) |> ignore
        grid

    let private statisticsPanel () =
        let card = layout [percent 100.0f] [fixedSize 40.0f; percent 100.0f]
        card.BackColor <- Color.White
        card.Padding <- Padding(12, 0, 12, 10)
        card.Controls.Add(sectionTitle "Class statistics", 0, 0)

        // A narrow or short window can still reach every statistic and scroll through long ties.
        let scroll = new Panel(Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty)
        card.Controls.Add(scroll, 0, 1)
        let metrics = layout [percent 55.0f; percent 45.0f]
                             (List.replicate 8 (fixedSize 25.0f) @
                              [fixedSize 25.0f; fixedSize 45.0f; fixedSize 25.0f; fixedSize 45.0f])
        metrics.Dock <- DockStyle.Top
        metrics.Height <- 340
        scroll.Controls.Add(metrics)

        let metric row caption =
            metrics.Controls.Add(label caption, 0, row)
            let value = label ""
            value.AccessibleName <- caption
            value.TextAlign <- ContentAlignment.MiddleRight
            metrics.Controls.Add(value, 1, row)
            value
        let total = metric 0 "Total students"
        let classAverage = metric 1 "Class average"
        let passed = metric 2 "Passed students"
        let failed = metric 3 "Failed students"
        let passRate = metric 4 "Pass rate"
        let failRate = metric 5 "Fail rate"
        let highest = metric 6 "Highest grade"
        let lowest = metric 7 "Lowest grade"
        passed.ForeColor <- green
        failed.ForeColor <- red

        let ranking row caption =
            let heading = label caption
            metrics.Controls.Add(heading, 0, row)
            metrics.SetColumnSpan(heading, 2)
            let names = new TextBox(AccessibleName = caption, ReadOnly = true, Multiline = true,
                                    Dock = DockStyle.Fill, BackColor = canvas, ForeColor = navy,
                                    BorderStyle = BorderStyle.FixedSingle, ScrollBars = ScrollBars.Vertical,
                                    Margin = Padding(0, 0, 0, 3))
            metrics.Controls.Add(names, 0, row + 1)
            metrics.SetColumnSpan(names, 2)
            names
        let top = ranking 8 "Top student"
        let bottom = ranking 10 "Lowest average student"

        let namesAndAverages = function
            | [] -> "—"
            | students ->
                students |> List.map (fun s ->
                    let average = GradeService.calculateAverage s.Grades |> decimalText
                    sprintf "%s (#%d)   %s" s.Name s.Id average)
                |> String.concat Environment.NewLine

        let display (stats: ClassStatistics) =
            total.Text <- string stats.TotalStudents
            classAverage.Text <- if stats.TotalStudents = 0 then "—" else decimalText stats.ClassAverage
            passed.Text <- string stats.PassedStudents
            failed.Text <- string stats.FailedStudents
            passRate.Text <- decimalText stats.PassRate + "%"
            failRate.Text <- decimalText stats.FailRate + "%"
            highest.Text <- stats.HighestGrade |> Option.map gradeText |> Option.defaultValue "—"
            lowest.Text <- stats.LowestGrade |> Option.map gradeText |> Option.defaultValue "—"
            top.Text <- namesAndAverages stats.TopStudents
            bottom.Text <- namesAndAverages stats.LowestAverageStudents
        card, display

    let create role (admin: AdminSession option) (addAdmin: (IWin32Window -> unit) option) path onSwitchRole =
        let signedInAs = admin |> Option.map (fun a -> $" ({a.Username})") |> Option.defaultValue ""
        let form = new Form(Text = $"Student Grades Management — {role}{signedInAs}", ClientSize = Size(1070, 680),
                            MinimumSize = Size(790, 520), StartPosition = FormStartPosition.CenterScreen,
                            BackColor = canvas, Font = new Font("Segoe UI", 10.0f))
        form.AutoScaleDimensions <- SizeF(96.0f, 96.0f)
        form.AutoScaleMode <- AutoScaleMode.Dpi
        let root = layout [percent 100.0f] [fixedSize 62.0f; percent 100.0f]
        form.Controls.Add(root)
        let header = layout [percent 100.0f; SizeType.AutoSize, 0.0f] [percent 100.0f]
        header.BackColor <- navy
        header.Padding <- Padding(18, 0, 18, 0)
        let title = label "Student Grades Management"
        title.Font <- new Font("Segoe UI", 17.0f, FontStyle.Bold)
        title.ForeColor <- Color.White
        header.Controls.Add(title, 0, 0)
        let headerActions = new FlowLayoutPanel(AutoSize = true, WrapContents = false,
                                                Anchor = AnchorStyles.Right, Margin = Padding.Empty)
        let sample = button "Load Sample Data" navy Color.White
        let switchRole = button "Switch role" navy Color.White
        let exit = button "Exit" navy Color.White
        exit.Margin <- Padding.Empty
        let addAdminButton = addAdmin |> Option.map (fun _ -> button "Add Admin" navy Color.White)
        for control in [sample] @ Option.toList addAdminButton @ [switchRole; exit] do headerActions.Controls.Add(control)
        match addAdmin, addAdminButton with
        | Some show, Some control -> control.Click.Add(fun _ -> show form)
        | _ -> ()
        header.Controls.Add(headerActions, 1, 0)
        switchRole.Click.Add(fun _ ->
            onSwitchRole ()
            form.Close())
        exit.Click.Add(fun _ -> form.Close())
        root.Controls.Add(header, 0, 0)

        let body = layout [percent 100.0f] [fixedSize 149.0f; percent 100.0f]
        body.Padding <- Padding(14)
        root.Controls.Add(body, 0, 1)
        let editor = layout [percent 18.0f; percent 31.0f; percent 51.0f]
                            [fixedSize 35.0f; fixedSize 23.0f; fixedSize 32.0f; percent 100.0f]
        editor.BackColor <- Color.White
        editor.Padding <- Padding(12, 2, 0, 0)
        editor.Margin <- Padding(0, 0, 0, 12)
        body.Controls.Add(editor, 0, 0)
        let editorTitle = sectionTitle "Student details"
        editor.Controls.Add(editorTitle, 0, 0)
        editor.SetColumnSpan(editorTitle, 3)
        let idBox = input "StudentId" "Student ID"
        let nameBox = input "StudentName" "Student name"
        let gradesBox = input "StudentGrades" "Grades"
        gradesBox.PlaceholderText <- "80, 90, 75"
        for col, caption, field in
            [0, "Student ID", idBox; 1, "Student name", nameBox; 2, "Grades (comma-separated)", gradesBox] do
            editor.Controls.Add(label caption, col, 1)
            editor.Controls.Add(field, col, 2)
        let actions = new FlowLayoutPanel(Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty)
        editor.Controls.Add(actions, 0, 3)
        editor.SetColumnSpan(actions, 3)
        let add = button "Add Student" Color.White navy
        let update = button "Update Student" navy Color.White
        let delete = button "Delete Student" red Color.White
        let clear = button "Clear" navy Color.White
        for control in [add; update; delete; clear] do actions.Controls.Add(control)

        let content = layout [percent 65.0f; percent 35.0f] [percent 100.0f]
        body.Controls.Add(content, 0, 1)
        let register = layout [percent 100.0f; fixedSize 120.0f; SizeType.AutoSize, 0.0f]
                              [fixedSize 40.0f; percent 100.0f]
        register.BackColor <- Color.White
        register.Padding <- Padding(12, 0, 12, 12)
        register.Margin <- Padding(0, 0, 12, 0)
        register.Controls.Add(sectionTitle "Student register", 0, 0)
        let searchBox = input "SearchStudentId" "Search by student ID"
        searchBox.PlaceholderText <- "Student ID"
        searchBox.Dock <- DockStyle.None
        searchBox.Anchor <- AnchorStyles.Left ||| AnchorStyles.Right
        let search = button "Search Student" navy Color.White
        search.Name <- "SearchStudent"
        search.Anchor <- AnchorStyles.Right
        search.Margin <- Padding.Empty
        register.Controls.Add(searchBox, 1, 0)
        register.Controls.Add(search, 2, 0)
        let grid = studentGrid ()
        let gridArea = new Panel(Dock = DockStyle.Fill, Margin = Padding.Empty)
        let empty = label (if role = Viewer then "No students in the register." else "Add a student or load sample data to see the class here.")
        empty.Dock <- DockStyle.Bottom
        empty.Height <- 52
        empty.TextAlign <- ContentAlignment.MiddleCenter
        gridArea.Controls.Add(grid)
        gridArea.Controls.Add(empty)
        register.Controls.Add(gridArea, 0, 1)
        register.SetColumnSpan(gridArea, 3)
        content.Controls.Add(register, 0, 0)
        let statsCard, showStatistics = statisticsPanel ()
        content.Controls.Add(statsCard, 1, 0)

        let initialStudents, startupNotice, canEdit =
            match Persistence.load role path with
            | Ok (loaded, notice) -> loaded, notice, role = Admin
            | Error message ->
                empty.Text <- "The student register could not be loaded."
                [], Some (message + " Reopen the application after resolving the file problem."), false
        let mutable students = initialStudents
        for action in [add; update; delete; sample] do action.Enabled <- canEdit
        nameBox.ReadOnly <- not canEdit
        gradesBox.ReadOnly <- not canEdit
        let mutable refreshing = false
        let selectedStudent () =
            if grid.SelectedRows.Count = 0 then None
            else
                match grid.SelectedRows.[0].Tag with
                | :? int as id -> StudentService.findStudent id students
                | _ -> None

        let showSelection () =
            let selection = selectedStudent ()
            idBox.ReadOnly <- not canEdit || selection.IsSome
            add.Enabled <- canEdit && selection.IsNone
            match selection with
            | Some student ->
                idBox.Text <- string student.Id
                nameBox.Text <- student.Name
                gradesBox.Text <- gradesText student.Grades
            | None ->
                idBox.Clear()
                nameBox.Clear()
                gradesBox.Clear()

        let clearSelection () =
            grid.CurrentCell <- null
            grid.ClearSelection()
            showSelection ()
            idBox.Focus() |> ignore

        let selectRow id =
            let row = grid.Rows |> Seq.cast<DataGridViewRow> |> Seq.tryFind (fun row -> unbox<int> row.Tag = id)
            match row with
            | Some row ->
                grid.CurrentCell <- row.Cells.[0]
                row.Selected <- true
                true
            | None -> false

        // Rebuilding rows raises selection events before their student IDs have been attached.
        let refresh keepId =
            refreshing <- true
            try
                grid.Rows.Clear()
                for student in students do
                    let status = GradeService.getStudentStatus student
                    let index = grid.Rows.Add([| box student.Id; box student.Name; box (gradesText student.Grades)
                                                 box (GradeService.calculateAverage student.Grades |> decimalText); box status |])
                    let row = grid.Rows.[index]
                    row.Tag <- box student.Id
                    let color = if status = "Pass" then green else red
                    row.Cells.["Status"].Style.ForeColor <- color
                    row.Cells.["Status"].Style.SelectionForeColor <- color
                grid.CurrentCell <- null
                grid.ClearSelection()
                keepId |> Option.iter (selectRow >> ignore)
                empty.Visible <- List.isEmpty students
                students |> GradeService.calculateClassStatistics |> showStatistics
            finally
                refreshing <- false
            showSelection ()

        let warn (message: string) =
            MessageBox.Show(form, message, "Student details", MessageBoxButtons.OK, MessageBoxIcon.Warning) |> ignore
        let confirm (message: string) =
            MessageBox.Show(form, message, "Student register", MessageBoxButtons.YesNo,
                            MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) = DialogResult.Yes
        let commit keepId = function
            | Error message -> warn message
            | Ok updated ->
                match Persistence.save role path students updated with
                | Error message -> warn message
                | Ok () ->
                    students <- updated
                    refresh keepId
        let readFields () = Validation.parseStudent idBox.Text nameBox.Text gradesBox.Text
        let searchById () =
            match Validation.parseId searchBox.Text with
            | Error message -> warn message
            | Ok id when selectRow id ->
                showSelection ()
                grid.Focus() |> ignore
            | Ok id -> warn $"No student with ID {id} was found."

        grid.SelectionChanged.Add(fun _ -> if not refreshing then showSelection ())
        search.Click.Add(fun _ -> searchById ())
        searchBox.KeyDown.Add(fun e ->
            if e.KeyCode = Keys.Enter then
                e.SuppressKeyPress <- true
                searchById ())
        clear.Click.Add(fun _ -> clearSelection ())
        add.Click.Add(fun _ ->
            readFields () |> Result.bind (fun s -> StudentService.addStudent s students) |> commit None)
        update.Click.Add(fun _ ->
            match selectedStudent () with
            | None -> warn "Select a student from the register before updating."
            | Some student ->
                readFields () |> Result.bind (fun s -> StudentService.updateStudent s students) |> commit (Some student.Id))
        delete.Click.Add(fun _ ->
            match selectedStudent () with
            | None -> warn "Select a student from the register before deleting."
            | Some s ->
                if confirm (sprintf "Delete %s (ID %d) from the register?" s.Name s.Id) then
                    StudentService.removeStudent s.Id students |> commit None)
        sample.Click.Add(fun _ ->
            if List.isEmpty students || confirm "Replace all current students with the five sample students?" then
                Ok SampleData.students |> commit None)
        refresh None
        form.Shown.Add(fun _ ->
            startupNotice |> Option.iter warn
            clearSelection ())
        form

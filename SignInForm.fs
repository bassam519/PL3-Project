namespace StudentGradesManagement

open System.Drawing
open System.Windows.Forms

module SignInForm =
    let chooseRole credentialPath configured =
        use form = new Form(Text = "Student Grades Management", AutoSize = true,
                            AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog,
                            MaximizeBox = false, MinimizeBox = false, StartPosition = FormStartPosition.CenterScreen,
                            Font = new Font("Segoe UI", 10.f))
        let fields = new TableLayoutPanel(AutoSize = true, ColumnCount = 1, Padding = Padding(16))
        form.Controls.Add(fields)
        let add (control: Control) = fields.Controls.Add(control)
        let caption text = add (new Label(Text = text, AutoSize = true))
        let textBox label secret =
            caption label
            let input = new TextBox(AccessibleName = label, Width = 360, UseSystemPasswordChar = secret)
            add input
            input
        let passwordBox label = textBox label true

        if configured then caption "Sign in to edit, or continue as Viewer to see grades and reports."
        else caption "Create the original admin account for this gradebook (password of at least 12 characters)."
        let username = textBox "Admin username" false
        if configured && Access.usesLegacyCredential credentialPath = Ok true then
            username.Text <- Access.legacyUsername
        let password = passwordBox "Admin password"
        let confirmation = if configured then None else Some (passwordBox "Confirm password")
        let errorLabel = new Label(AutoSize = true, MaximumSize = Size(360, 0), ForeColor = Color.DarkRed)
        add errorLabel
        let actions = new FlowLayoutPanel(AutoSize = true, WrapContents = false)
        add actions
        let admin = new Button(Text = (if configured then "Continue as Admin" else "Set password and open"), AutoSize = true)
        actions.Controls.Add(admin)
        form.AcceptButton <- admin
        let mutable role = None
        let finish chosen =
            role <- Some chosen
            form.DialogResult <- DialogResult.OK
        admin.Click.Add(fun _ ->
            let result =
                match confirmation with
                | Some box when box.Text <> password.Text -> Error "The two passwords must match."
                | Some _ -> Access.createAdmin credentialPath username.Text password.Text
                | None -> Access.signInAdmin credentialPath username.Text password.Text
            match result with
            | Ok session -> finish (Admin, Some session)
            | Error reason ->
                errorLabel.Text <- reason
                password.SelectAll()
                password.Focus() |> ignore)
        if configured then
            let viewer = new Button(Text = "Continue as Viewer", AutoSize = true)
            actions.Controls.Add(viewer)
            viewer.Click.Add(fun _ -> finish (Viewer, None))
        let exit = new Button(Text = "Exit", AutoSize = true, DialogResult = DialogResult.Cancel)
        actions.Controls.Add(exit)
        form.CancelButton <- exit
        form.ActiveControl <- (if username.Text = "" then username else password)
        form.ShowDialog() |> ignore
        role

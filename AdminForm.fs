namespace StudentGradesManagement

open System.Drawing
open System.Windows.Forms

module AdminForm =
    /// Lets the signed-in owner create another admin account.
    let showAddAdmin credentialPath (session: AdminSession) (parent: IWin32Window) =
        use form = new Form(Text = "Add admin", AutoSize = true,
                            AutoSizeMode = AutoSizeMode.GrowAndShrink, FormBorderStyle = FormBorderStyle.FixedDialog,
                            MaximizeBox = false, MinimizeBox = false, ShowInTaskbar = false,
                            StartPosition = FormStartPosition.CenterParent, Font = new Font("Segoe UI", 10.f))
        let fields = new TableLayoutPanel(AutoSize = true, ColumnCount = 1, Padding = Padding(16))
        form.Controls.Add(fields)
        let add (control: Control) = fields.Controls.Add(control)
        let caption text = add (new Label(Text = text, AutoSize = true, MaximumSize = Size(360, 0)))
        let textBox label secret =
            caption label
            let input = new TextBox(AccessibleName = label, Width = 360, UseSystemPasswordChar = secret)
            add input
            input

        let existing =
            match Access.listAdmins credentialPath with
            | Ok names -> String.concat ", " names
            | Error _ -> "—"
        caption $"Current admins: {existing}"
        let username = textBox "New admin username" false
        let password = textBox "Password (at least 12 characters)" true
        let confirmation = textBox "Confirm password" true
        let errorLabel = new Label(AutoSize = true, MaximumSize = Size(360, 0), ForeColor = Color.DarkRed)
        add errorLabel
        let actions = new FlowLayoutPanel(AutoSize = true, WrapContents = false)
        add actions
        let create = new Button(Text = "Add admin", AutoSize = true)
        let cancel = new Button(Text = "Cancel", AutoSize = true, DialogResult = DialogResult.Cancel)
        actions.Controls.Add(create)
        actions.Controls.Add(cancel)
        form.AcceptButton <- create
        form.CancelButton <- cancel
        create.Click.Add(fun _ ->
            let result =
                if password.Text <> confirmation.Text then Error "The two passwords must match."
                else Access.addAdmin credentialPath session username.Text password.Text
            match result with
            | Ok () ->
                MessageBox.Show(form, $"{username.Text.Trim()} can now sign in as Admin.", "Add admin",
                                MessageBoxButtons.OK, MessageBoxIcon.Information) |> ignore
                form.DialogResult <- DialogResult.OK
            | Error reason ->
                errorLabel.Text <- reason
                password.Clear()
                confirmation.Clear()
                username.Focus() |> ignore)
        form.ActiveControl <- username
        form.ShowDialog(parent) |> ignore

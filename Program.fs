module StudentGradesManagement.Program

open System
open System.IO
open System.Windows.Forms

let runGradebook (path: string) =
    let showError (reason: string) =
        MessageBox.Show(reason, "Student Grades Management", MessageBoxButtons.OK, MessageBoxIcon.Error) |> ignore
    if String.IsNullOrEmpty path then showError "The local application data folder is unavailable."
    else
        let credentialPath = Path.Combine(Path.GetDirectoryName path, "admins.json")
        let mutable chooseRole = true
        while chooseRole do
            chooseRole <- false
            match Access.isConfigured credentialPath with
            | Error reason -> showError reason
            | Ok configured ->
                match SignInForm.chooseRole credentialPath configured with
                | Some (role, admin) ->
                    // Only the original admin may add admins, and only from inside a signed-in session.
                    let addAdmin =
                        admin |> Option.filter (fun a -> a.IsOwner)
                              |> Option.map (fun a -> fun parent -> AdminForm.showAddAdmin credentialPath a parent)
                    use form = MainForm.create role admin addAdmin path (fun () -> chooseRole <- true)
                    Application.Run(form)
                | None -> ()

[<EntryPoint; STAThread>]
let main _ =
    Application.SetHighDpiMode(HighDpiMode.PerMonitorV2) |> ignore
    Application.EnableVisualStyles()
    Application.SetCompatibleTextRenderingDefault(false)
    runGradebook (Persistence.defaultPath ())
    0

namespace StudentGradesManagement

open System
open System.IO
open System.Security.Cryptography
open System.Text.Json

/// A signed-in administrator. The owner is the admin created at first setup; only the owner can add admins.
type AdminSession = { Username: string; IsOwner: bool }

/// One admin account as saved in admins.json: a salted PBKDF2 password verifier, never the password.
type StoredAdmin = { Username: string; Salt: string; Hash: string }

module Access =
    let private saltSize = 16
    let private hashSize = 32
    /// The username given to the single admin of a gradebook set up before named accounts existed.
    let legacyUsername = "admin"

    let private hash (password: string) (salt: byte[]) =
        Rfc2898DeriveBytes.Pbkdf2(password, salt, 600_000, HashAlgorithmName.SHA256, hashSize)

    let private options = JsonSerializerOptions(WriteIndented = true, RespectRequiredConstructorParameters = true)

    // Older versions kept one password verifier in admin.credential beside the admin list.
    let private legacyPath (path: string) =
        Path.Combine(Path.GetDirectoryName(Path.GetFullPath path), "admin.credential")

    let private sameName (a: string) (b: string) = String.Equals(a.Trim(), b.Trim(), StringComparison.OrdinalIgnoreCase)

    let private withCredentialFile action =
        try action () with
        | :? IOException as error -> Error $"Cannot access the admin credentials. {error.Message}"
        | :? UnauthorizedAccessException as error -> Error $"Cannot access the admin credentials. {error.Message}"
        | :? JsonException
        | :? FormatException -> Error "The admin credentials could not be read."

    let private exists (path: string) =
        try
            File.GetAttributes path |> ignore
            true
        with
        | :? FileNotFoundException | :? DirectoryNotFoundException -> false

    let private newAdmin (username: string) password =
        let salt = RandomNumberGenerator.GetBytes saltSize
        { StoredAdmin.Username = username.Trim(); Salt = Convert.ToBase64String salt; Hash = Convert.ToBase64String(hash password salt) }

    let private readLegacy path =
        use stream = File.OpenRead path
        if stream.Length <> int64 (saltSize + hashSize) then Error "The admin credentials could not be read."
        else
            let salt = Array.zeroCreate<byte> saltSize
            let storedHash = Array.zeroCreate<byte> hashSize
            stream.ReadExactly(salt, 0, saltSize)
            stream.ReadExactly(storedHash, 0, hashSize)
            Ok [ { StoredAdmin.Username = legacyUsername; Salt = Convert.ToBase64String salt; Hash = Convert.ToBase64String storedHash } ]

    /// The admins in creation order: the first one is the owner. Empty when the gradebook is not set up.
    let private readAdmins path =
        if exists path then
            let text = File.ReadAllText path
            let admins = JsonSerializer.Deserialize<StoredAdmin list>(text, options)
            if obj.ReferenceEquals(admins, null) || List.isEmpty admins
               || admins |> List.exists (fun a -> obj.ReferenceEquals(a, null) || isNull a.Username || isNull a.Salt || isNull a.Hash) then
                Error "The admin credentials could not be read."
            else Ok admins
        elif exists (legacyPath path) then readLegacy (legacyPath path)
        else Ok []

    let private writeAdmins (path: string) (admins: StoredAdmin list) overwrite =
        let directory = Path.GetDirectoryName(Path.GetFullPath path)
        Directory.CreateDirectory directory |> ignore
        let temp = Path.Combine(directory, Path.GetRandomFileName())
        try
            do
                use stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                JsonSerializer.Serialize(stream, admins, options)
                stream.Flush(true)
            File.Move(temp, path, overwrite)
        finally
            if File.Exists temp then File.Delete temp

    // Serializes changes to the admin list across running instances.
    let private withLock (path: string) action =
        let fullPath = Path.GetFullPath path
        Directory.CreateDirectory(Path.GetDirectoryName fullPath) |> ignore
        use guard = new FileStream(fullPath + ".lock", FileMode.OpenOrCreate, FileAccess.ReadWrite,
                                   FileShare.None, 1, FileOptions.DeleteOnClose)
        action ()

    let private validateNew (username: string) (password: string) =
        let name = if isNull username then "" else username.Trim()
        if name.Length < 3 || name.Length > 32 then
            Error "Choose a username with 3 to 32 characters."
        elif name |> Seq.exists (fun c -> not (Char.IsLetterOrDigit c || c = '.' || c = '_' || c = '-')) then
            Error "A username may contain only letters, digits, periods, underscores, and hyphens."
        elif String.IsNullOrWhiteSpace password || password.Length < 12 then
            Error "Choose an admin password with at least 12 characters."
        else Ok ()

    let isConfigured path =
        withCredentialFile (fun () -> Ok (exists path || exists (legacyPath path)))

    /// True when only the pre-accounts password exists, so the admin signs in as legacyUsername.
    let usesLegacyCredential path =
        withCredentialFile (fun () -> Ok (not (exists path) && exists (legacyPath path)))

    /// First-time setup: creates the owner account. Fails if the gradebook already has an admin.
    let createAdmin path username password =
        validateNew username password |> Result.bind (fun () ->
            withCredentialFile (fun () ->
                if exists (legacyPath path) then Error "This gradebook already has an admin."
                else
                    let owner = newAdmin username password
                    try
                        // Another instance that completes setup first keeps its account.
                        writeAdmins path [ owner ] false
                        Ok ({ Username = owner.Username; IsOwner = true } : AdminSession)
                    with :? IOException when exists path -> Error "This gradebook already has an admin."))

    let signInAdmin path (username: string) (password: string) =
        withCredentialFile (fun () ->
            readAdmins path |> Result.bind (fun admins ->
                let index = admins |> List.tryFindIndex (fun a -> not (isNull username) && sameName a.Username username)
                let matches =
                    match index with
                    | Some i when not (String.IsNullOrEmpty password) ->
                        let admin = admins.[i]
                        let expected = Convert.FromBase64String admin.Hash
                        CryptographicOperations.FixedTimeEquals(expected, hash password (Convert.FromBase64String admin.Salt))
                    | _ -> false
                match index with
                | Some i when matches -> Ok ({ Username = admins.[i].Username; IsOwner = (i = 0) } : AdminSession)
                | _ -> Error "Incorrect admin username or password."))

    /// Adds an admin account. Only the signed-in owner may do this.
    let addAdmin path (session: AdminSession) username password =
        validateNew username password |> Result.bind (fun () ->
            withCredentialFile (fun () ->
                withLock path (fun () ->
                    readAdmins path |> Result.bind (fun admins ->
                        match admins with
                        | owner :: _ when session.IsOwner && sameName owner.Username session.Username ->
                            if admins |> List.exists (fun a -> sameName a.Username username) then
                                Error $"An admin named {username.Trim()} already exists."
                            else
                                writeAdmins path (admins @ [ newAdmin username password ]) true
                                Ok ()
                        | _ -> Error "Only the original admin can add admins."))))

    let listAdmins path =
        withCredentialFile (fun () -> readAdmins path |> Result.map (List.map (fun a -> a.Username)))

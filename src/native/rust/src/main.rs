//! A published Rust program for the GeneralUpdate cross-language samples.
//!
//! Neither side links against the other. This program only starts `update/Client.exe`; the
//! Client downloads the new release and starts `update/Upgrade.exe`, which replaces this .exe
//! like any other file. Core never stops a running host itself, so the two cooperate through
//! one file: the Upgrade creates `generalupdate.stop` beside the executable and waits until
//! this program exits.
#![windows_subsystem = "windows"]

use std::{env, fs, path::Path, thread, time::Duration};

/// Set by build.ps1: `APP_VERSION=2.0.0.0 cargo build --release`.
const VERSION: &str = match option_env!("APP_VERSION") {
    Some(version) => version,
    None => "0.0.0.0",
};
const NAME: &str = "rust-app";
const STOP_FILE: &str = "generalupdate.stop";

fn main() {
    let args: Vec<String> = env::args().skip(1).collect();
    let has = |flag: &str| args.iter().any(|arg| arg == flag);
    let ignore_stop = has("--ignore-stop");

    if has("--version") {
        say(&format!("{} {}", NAME, VERSION));
        return;
    }
    let Ok(exe) = env::current_exe() else { return };
    let Some(dir) = exe.parent() else { return };
    let stop_file = dir.join(STOP_FILE);

    say(&format!(
        "{} {} pid={} language=rust",
        NAME,
        VERSION,
        std::process::id()
    ));
    if has("--check-update") {
        // The whole integration: start the updater that ships beside the program.
        let client = dir.join("update").join(if cfg!(windows) { "Client.exe" } else { "Client" });
        if let Err(error) = start(&client) {
            say(&format!("{}: cannot start the updater: {}", NAME, error));
        }
    }

    // Keep running until the upgrade process asks this program to exit.
    while ignore_stop || !stop_file.exists() {
        thread::sleep(Duration::from_millis(100));
    }
    let _ = fs::remove_file(&stop_file);
    say(&format!(
        "{}: {} found, exiting so the upgrade can replace the files",
        NAME, STOP_FILE
    ));
}

/// Console output is optional: it is lost when the updater relaunches this program.
fn say(message: &str) {
    use std::io::Write;
    let _ = writeln!(std::io::stdout(), "{}", message);
}

#[cfg(windows)]
fn start(program: &Path) -> std::io::Result<()> {
    use std::os::windows::process::CommandExt;
    // CREATE_NO_WINDOW: a program without a console must not flash one for its updater.
    const CREATE_NO_WINDOW: u32 = 0x0800_0000;
    std::process::Command::new(program)
        .creation_flags(CREATE_NO_WINDOW)
        .spawn()?;
    Ok(())
}

#[cfg(not(windows))]
fn start(program: &Path) -> std::io::Result<()> {
    std::process::Command::new(program).spawn()?;
    Ok(())
}

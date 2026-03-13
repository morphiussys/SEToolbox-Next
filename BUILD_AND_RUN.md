# How to Build and Run SEToolbox

This guide provides instructions on how to build and run the SEToolbox application. SEToolbox is a C# .NET Framework WPF (Windows Presentation Foundation) application, and as such, it requires a Windows environment with the appropriate development tools to build and run.

## Prerequisites

*   **Operating System**: Windows (Windows 10 or newer recommended).
*   **Integrated Development Environment (IDE)**:
    *   **Visual Studio** (2019 or newer, with ".NET desktop development" workload installed) - **Recommended**.
    *   Alternatively, the **.NET Framework SDK** (version 4.8 or newer) and **MSBuild** tools.

## Building the Project

The project can be built using either Visual Studio or the command-line `msbuild` tool.

### Option 1: Using Visual Studio (Recommended)

1.  **Open the Solution**:
    *   Navigate to the project root directory (`/mnt/c/Projects/SE/SEToolbox/`).
    *   Locate the solution file: `SEToolbox.sln`.
    *   Double-click `SEToolbox.sln` to open it in Visual Studio.
2.  **Build the Solution**:
    *   In Visual Studio, go to the "Build" menu.
    *   Select "Build Solution" (or press `Ctrl+Shift+B`).
    *   Ensure that the build configuration is set to "Release" and the platform to "Any CPU" or "x64" (matching your system and desired output).

### Option 2: Using MSBuild (Command Line)

1.  **Open Developer Command Prompt**:
    *   Search for "Developer Command Prompt for VS [Your Version]" in the Windows Start Menu and open it.
2.  **Navigate to Project Directory**:
    *   In the Developer Command Prompt, navigate to the project root directory:
        ```cmd
        cd C:\Projects\SE\SEToolbox
        ```
3.  **Build the Solution**:
    *   Execute the following command to build the solution in Release configuration for AnyCPU:
        ```cmd
        msbuild SEToolbox.sln /p:Configuration=Release /p:Platform="Any CPU"
        ```
    *   If you need to target a specific platform (e.g., x64):
        ```cmd
        msbuild SEToolbox.sln /p:Configuration=Release /p:Platform=x64
        ```

## Running the Application

After a successful build, the executable (`.exe`) files will be located in the `SEToolbox/Bin/` directory, typically structured like `SEToolbox/Bin/[Platform]/[Configuration]/`.

For example:
*   `SEToolbox/Bin/Any CPU/Release/SEToolbox.exe`
*   `SEToolbox/Bin/x64/Release/SEToolbox.exe`

1.  **Locate the Executable**: Navigate to the appropriate output directory (e.g., `C:\Projects\SE\SEToolbox\SEToolbox\Bin\Any CPU\Release`).
2.  **Launch the Application**: Double-click `SEToolbox.exe`.

## Important Notes

*   **Localization (`.resx`) Update**: For the user interface to display correctly, especially with the recent localization changes, you *must manually add the following string resources* to the `SEToolbox/Properties/Resources.resx` file in Visual Studio:
    *   **Name:** `DefaultLabel`, **Value:** `Default`
    *   **Name:** `MinLabel`, **Value:** `Min`
    *   **Name:** `MaxLabel`, **Value:** `Max`
    *   **Name:** `XLabel`, **Value:** `X`
    *   **Name:** `YLabel`, **Value:** `Y`
    *   **Name:** `ZLabel`, **Value:** `Z`
    *   **Name:** `ErrorConverterNotSupportedBack`, **Value:** `{0} does not support converting back.`
    *   Without these, the application will still run, but corresponding labels in the UI (e.g., in the Component List) will appear blank or as format strings.

*   **Pre-compiled Binaries**: If you encounter issues building or prefer not to build, there might be pre-compiled binaries in the `App/` directory from previous builds. However, these will not include the recent changes made to the codebase. Building the project after these changes is recommended to ensure you are running the latest version.

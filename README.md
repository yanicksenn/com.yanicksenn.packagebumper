# Package Bumper

A Unity utility that allows easily bumping versions of embedded Unity packages and releasing them via Git.

## Installation

1. Open your Unity project.
2. Go to **Window** > **Package Manager**.
3. Click the **+** button in the top-left corner and select **Add package from git URL...**.
4. Enter the following URL:
   ```
   https://github.com/yanicksenn/com.yanicksenn.packagebumper.git
   ```
5. Click **Add**.

## Features

*   **Bump Version**: Easily increment the Major, Minor, or Patch version of any embedded package in your project.
*   **Release Automation**: Streamlines the release process by automatically handling git operations:
    *   Updates `package.json`.
    *   Stages and commits changes (`chore(release): <version>`).
    *   Creates a git tag (`<version>`).
    *   Pushes code and tags to the remote repository.

## Usage

1. Navigate to **Tools** > **Package Bumper** > **Bump & Release Version** in the Unity menu.
2. In the **Package Bumper** window:
    *   Select the target embedded package from the **Package** dropdown.
    *   Review the current **Version**.
    *   Click **Bump Major**, **Bump Minor**, or **Bump Patch** to update the version number.
3. Once the desired version is set, click **Release** to commit, tag, and push the changes to your git repository.

## License

This project is licensed under the MIT License.

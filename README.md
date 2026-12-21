<img src="https://img.shields.io/badge/license-GPL-green">

# Hasher
The open source repository for Hasher.

This program is an open source alternative to using the program of the same name written by Karen of Karen's Powertools. This program is written in a modern programming language (VB.NET) as versus what Karen's version which was written in classic VB.

It's fully multi-threaded with support to accept multiple files from Windows Explorer thanks to the interprocess communication link.

I encourage you to look at the source code, read, and understand it. If you want to contribute, please... go right ahead and do so. I'll welcome the help. Submit patches along with a pull request and if the additions are good and will improve the program, I'll approve the pull request and merge it into the main branch.

All active development occurs in the dev branch, that's where changes to the code happen and testing takes place. Only after the changes are proven to be stable does the code from the dev branch get merged into the main branch for public deployment.

**Thursday, August 4th, 2022 Update**

This program is now in maintenence mode. Active development has ceased, only bug fixes will be introduced from this point on but since it's quite a stable program so I figure that even that won't happen. The dev branch for testing new code has been removed as well.

**Friday, December 9th, 2022 Update**

I've done some under the hood improvements and some bug fixes since Thursday, August 4th, 2022.

**Tuesday, September 26th, 2023 Update**

Once again, like I stated back on Thursday, August 4th, 2022, this program will go back into maintenence mode and active development will cease.

## License Change Notice
As of October 24th, 2024, this project is now licensed under the GPL License. 
Please refer to the LICENSE file for the updated terms. Previous versions were licensed under the MIT License.

## Contributions
We welcome contributions to Hasher! If you’ve made improvements or fixes, please submit a pull request. All contributions must comply with the GPLv3 license, which means any modifications you make should also be shared with the community.

## Security & Transparency

This project is fully open source. GitHub Actions now compiles and packages the program, and GitHub Releases hosts the downloads and their SHA-256 checksums.

Previously, I built the program on my own computer and uploaded it myself. You had to take my word that the download came from the source code in this repository. Now you can see which commit a release was built from, read the workflow that built it, and inspect the build logs under the Actions tab. You can also compare the SHA-256 checksum of your download with the one published alongside it.

## System Requirements
Microsoft .NET 10 Desktop Runtime

You can either <a href="https://www.toms-world.org/getdotnet10desktopruntime.php">click here</a> that automatically directs you to the latest version of the .NET 10 Desktop Runtime, or you can execute "winget install Microsoft.DotNet.DesktopRuntime.10" at the command line.

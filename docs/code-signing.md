# Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org). SignPath has still to take this project in: until then no release is signed, and each says so.

**What is signed:** the setup program and the app's own programs in it, built by GitHub from this repository, [tks-assistant](https://github.com/TheKrystalShip/tks-assistant) and [tks-voice](https://github.com/TheKrystalShip/tks-voice), at the commits that
`deploy/windows/parts.env` names. The libraries of others are carried as their publishers made them.

**Who does what:**

- Committers and reviewers: [members of TheKrystalShip](https://github.com/orgs/TheKrystalShip/people)
- Approvers: [Flysenberg](https://github.com/Flysenberg)

**Privacy policy:** This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it. What is said, the pictures of the screen and what the assistant remembers stay on the computer. The app
downloads the models a person picks from Hugging Face and llama.cpp from GitHub, and their [privacy](https://huggingface.co/privacy) [policies](https://docs.github.com/site-policy/privacy-policies/github-general-privacy-statement) hold there. The setup program downloads
Microsoft's WebView2 on a computer that has none.

**Removing it:** Windows' *Settings*, *Apps*, *TKS Assistant*. It asks whether the models, the settings and the memory go too.

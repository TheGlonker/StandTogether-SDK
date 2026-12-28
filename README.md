# StandTogetherSDK

Make your own avatars for Stand Together, the co-op mod for Gunman Contracts - Stand Alone.

## Install

You need [Git](https://git-scm.com) and Unity 6000.0.41f1, the same version the game uses. Start with a Universal 3D project.

1. Open **Window > Package Manager**.
2. Click **+** and pick **Install package from git URL**.
3. Paste this:

```
https://github.com/TheGlonker/StandTogether-SDK.git
```

## Make an avatar

1. Import your model into Unity. A T-pose works best.
2. Open **Stand Together > Avatar Maker**.
3. Drop the model in and give it a name.
4. Press **Build and install**.
5. In the game, pick it under **Multiplayer > Player > Avatar**. The mirror in the Range shows how it looks.

Size, direction, ground height and materials are fixed for you. If bones are missing, try **Find the bones for me**, or add a skeleton at [mixamo.com](https://www.mixamo.com).

## Share it

Finished avatars are in the `AvatarBundles` folder of your Unity project. Send the file with your avatar's name, the one without an extension. Everyone who wants to see it puts it here:

```
Gunman Contracts - Stand Alone/UserData/StandTogether/Avatars
```

Keep the file name the same for everyone, and only share models you are allowed to share.

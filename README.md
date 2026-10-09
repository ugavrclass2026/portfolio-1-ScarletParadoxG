# portfolio-1-ScarletParadoxG
Portfolio 1 — ScarletParadoxG

Charlie Bragg
![headshot](headshot.png)

# Bio

I'm Charlie, a 4th year comp sci major. I have a particular fondness for game design and mechanical interaction, so these demos are examples of the skills I've learned over the years, as well as the new understanding I've gained with VR. I always try to focus on creating systems that are engaging and interesting, so I hope these games are a good showcase of that! 

# Demos

| Demo | Link | Video | Purpose |
|---|---|---|---|
| Demo1 | https://scarletparadoxg.github.io/ | https://youtu.be/2geSljb3LGE | Showcases basic visual features like textures, normals, and lighting, as well as showcasing nested movement through the lens of a Ferris wheel. |
| Demo2 | https://github.com/ugavrclass2026/portfolio-1-ScarletParadoxG/releases/tag/Demo2-v1.0 | https://youtu.be/Yg1NHwAVyBQ | Showcases unity's physics systems in depth with a realistic recreation of baseball; shows how multiple systems can all inflict forces on one ball, like gravity, spin, wind, bounce, and friction. |
| Demo3 | https://github.com/ugavrclass2026/portfolio-1-ScarletParadoxG/releases/tag/Demo3-v1.0 | https://youtu.be/xhwFuJSq24Q | Showcases interaction and tracking in a VR space by making the user open 6 containers using different methods; shows how detectors, limiters, triggers, and constrains all work together to run a stable state machine. |
| Demo4 | https://github.com/ugavrclass2026/portfolio-1-ScarletParadoxG/releases/tag/Demo4-v1.0 | https://youtu.be/OY8dkS-j33Q | Showcases locomotion in a VR space and what settings can allow for greater comfort by putting the user in a apple-hunting hedge maze. |

NOTE: I am aware the videos for Demo2-4 are a bit laggy. The VR footage had to be captured on a very weak computer through a sidequest cable link, so the stream ended up somewhat low quality. The framerate in the games themselves run perfectly fine.

# AI Tooling
For demo1, the web version of ChatGPT was used. This was not much of an issue since I built Demo1 to be only a single file.

For demos2-4, I opted to use a more elegant system. I used Claude AI's pro plan connected to the built-in Unity CLI that allowed it to directly build and test scenes. I issued commands through Claud's desktop application. I used opus 5.5.

For every demo, I started by creating an in depth document detailing what exactly I wanted the demo to be. This was not only to help myself figure out what I wanted, but also to have something to provide the AI as instruction for what to do. These documents included images, lists, and specification for how each demo should be made.

Afterward, I would scan through what the AI made to look for any obvious errors and tweak code I thought had issues. I would build, test the application, and repeatably playtest, noting down anything I wanted to fix. I would than instruct the AI to fix the issues, and repeated the test and fix loop until I was satisfied with the result.

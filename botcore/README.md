# BotCore

Two small, optional mods for the bot:

- `BotCore.Server.dll` goes on the game server.
- `BotCore.Client.dll` goes on each player's PC. It adds the bot tablet in game.

## BotCore.Server

It does these things:

- **Coins and mail.** The game's coin and mailbox commands (`trade atm`, `trade post`) look
  players up on Alta's old servers, which are gone, so on a normal server they fail with "Failed
  sending request". BotCore answers those lookups from the players online right now and from
  `users.json` in `%APPDATA%\TheModdingTavern`, the file TavernLib already keeps. That turns on
  `/atm`, `/mail`, `/shop`, `/sell`, `/balance` and `/withdraw`.
- **The bot tablet.** Players with BotCore.Client get a bubble on their quick access wheel that
  opens the bot's menu on their tablet. BotCore.Server checks each player's roles and passes what
  they press to the bot. See "The bot tablet" below.
- **Starts the bot with the server.** If a copy of the bot is in the server's `UserData` folder,
  under any folder name, BotCore starts it when the server starts. The bot then stays up until
  someone stops it. See "Start the bot with the game server" in SETUP.md.
- **Sets the bot up the first time.** In the background, while the server loads, BotCore runs
  `npm install` in the bot's folder.
- **Downloads and runs Node.js when none is found.** If the PC has no Node.js, BotCore downloads
  the official Windows x64 zip of Node.js 24 from nodejs.org into the bot's `node` folder, checks
  it against a SHA-256 built into BotCore, and runs the bot with it.

- **Moves players itself.** The bot's teleports (`/tp`, plots, the tablet) are server moves: the
  server sets the player where they go and holds them there a few seconds, so a modded game cannot
  skip them. A plot intruder is held outside for as long as their game still shows them inside.
- **Fences plots (1.10).** The server watches every player ten times a second. Someone who steps
  into a plot they may not enter is moved to its exit (the Town Hall by default) at once, and held
  there while their game still shows them inside. Owners and trusted players who walk out of their
  plot go to the exit too, unless the bot turns that off. Someone already inside when a plot is made
  or their trust is taken stays until they walk out.
- **Guards plots.** The bot sends its plots. Anything a player who is not the owner, trusted or plot
  staff grabs, docks, pours or splits from a plot is put back the way GrabGuard refuses a grab.
  Players with a bypass game role (Owner by default) may take things. Things carried on a player are
  never touched. Runs beside GrabGuard and TavernAnti.
- **Icons over names.** The bot sends each player's icon and the pictures from its `data/icons`
  folder; players with BotCore.Client 1.12 fetch a picture once, keep it, and see it beside the name.
- **Shows moves, bells, fireworks and pings (1.11).** Every `botcore move` tells players with
  BotCore.Client 1.13 near the start or the end, and the player moved, so their game plays the
  teleport effect. Bells, countdowns and fireworks go to every such player, a ping only to the admin
  who asked for it.

An empty file `UserData\BotCore\autostart-off.txt` turns all of the bot starting, installing and
downloading off.

### Install

1. Stop the game server.
2. Put `BotCore.Server.dll` in the server's `Mods` folder. If an older `BotCore.dll` is there,
   delete it: BotCore.Server replaces it, and stays off while the old one is still there.
3. Start the server. Its log shows `BotCore 1.9.0: 24 commands ready`, `The in-game bot tablet is
   on`, `Server moves are on`, and `Started the Discord bot` when a copy of the bot is in `UserData`.

## BotCore.Client

Players put `BotCore.Client.dll` in their game's `Mods` folder (PC, MelonLoader, the same place as
other client mods). On a server with BotCore.Server, a **Bot Menu** bubble shows on the quick access
wheel. It opens the tablet on the bot's menu. The bot builds every page, so a newer bot brings new
buttons without a new client.

- **Shop**: what the bot sells, your price and your ATM coins. Pick an item, then Buy 1, 5 or 10.
  It arrives in your mailbox, stacks in pouches. Items the server keeps for one job show only to
  players with that role.
- **Sell**: what the bot buys. Pick one to see the offer for what you carry, then Sell. Job items
  show only to that job here too.
- **Me**: your coins, Withdraw, a code to link Discord, your stats, where you are.
- **Plots**: your plots for players; list, create, edit and delete for staff.
- **Actions**: buttons the server owner made for your role.
- **Players**, **Cleanup**, **Server**, **Spawn**, **Move**: staff tools.
- **The big menu**: Spawn and Move have buttons that open a large menu in front of you instead of
  the tablet: Spawn a prefab (every prefab the game can spawn), Spawn an item (items only, with
  pictures, material and forged), and Move things. Search with the game's keyboard, page through
  the results, pick one, pick an amount, Spawn. Undo last spawn removes what you spawned in the last
  10 minutes, if it is still there unchanged. After a spawn, Move it opens the Move tab with the new
  thing picked. Move things picks what is near you or what you just spawned. Three ways to move it,
  all at once or as you like in Settings: grab handles on the thing itself (close your hand on an
  arrow to slide it, on a ring to turn it, walk around it while you work), compass buttons (North,
  South, East, West, Up, Down, and Yaw, Tip and Roll about the thing's own axes, the game's own
  select move and rotate), or buttons that follow where you look. Undo move puts it back.
  Step and Angle have - and + buttons (0.01 to 5 m, 1 to 180 degrees), and tapping the value lets
  you type any step from 0.005 to 10 m or any angle from 0.5 to 180 degrees. The menu opens in front
  of you and stays where it is: close your grip on the bar at either side to carry it, and Bring here
  puts it back in front of you (so does the tablet's menu button when the menu is out of view). The
  keyboard sits fixed under the menu and moves with it. Amounts go up to 9999 for items (type them or
  use - and +). Find nearest picks the closest one of the chosen prefab for moving, and Remove deletes
  the picked thing after a second tap. Walking 3 m from the menu closes it. Only you see the menu.
- **Control room** (staff, on the Players page): lifts you to a staff room high above the map, a
  10 by 10 m floor with the boards hung on its walls, so the middle stays free to walk and talk. The
  north wall is a big map screen with every player on it and a list of them beside the map: tap a
  name to open that player on the Players board, and tap a crowded spot on the map to list only the
  players there. The other walls hold Players, Cleanup and Server (east), Commands, Actions and Plots
  (south), Spawn, Shop and Sell (west), each board working like a tablet page. Up to eight staff can
  be up there at once and see each other. Leave on any board puts you back where you stood. Boards
  here opens six boards in a ring where you stand instead. If you quit while up there, the bot sends
  you back when you join.
- **Your own room**: Move on a board's header, then close your hand on the board and carry it. Let
  go and it stays, facing you, or snaps flat onto a wall when you let go near one. Hide (Home while
  moving) takes a board off your walls. Your layout is saved on your PC, and Settings, Room puts the
  boards back.
- **The room is guarded**: the server keeps its own floor and walls up there, so dropped items stay
  on the floor, and it watches a radius around the room (30 m by default). Anyone without the
  room role who gets inside, by flying or teleporting, is moved back out by the server; if they stay
  or come back within a minute they are kicked. Every move and kick goes to the audit and the Discord
  log.
- **Icons beside names** (1.12): one icon on the left of a player's name, staff first, else their
  job. It shows and hides with the game's own player names toggle, and stays clear of TavernVoice's
  icons on the right. The pictures are the ones you put in the bot's `data/icons` folder (see
  [Adding icons](../README.md#adding-icons)): add a PNG, or swap one for another with
  the same name and every client picks it up, with no client or server update.
- **Plot signs and borders** (1.12): a wooden sign at each plot's arrival spot opens the plot's
  panel when touched. While the bot tablet is open, chunk borders show around you, and plot walls are
  coloured by whether you own the plot, are trusted, are staff or are a stranger.
- **The control room** (1.12) is built from the game's own planks, stone and iron.
- **Moves feel like the game** (1.13): a bot move plays the game's own teleport effect and sound
  where the player leaves and where they land. Walking into a plot plays a soft chime and shows a
  small sign with the plot's name and its owner. Bells show a banner in front of you, and a restart
  counts down on it. Fireworks are the game's own sparkler bursts. A ping is a beam over one player
  that only the admin who tapped Ping sees. Needs BotCore.Server 1.11.
- **Others see your tablet**: players near you see the page you have open on your bot tablet, drawn
  on your tablet. Each of them sees only the rows their own role opens: a player looking at a staff
  tablet sees the shop, sell and other player rows, staff see everything. Me (your link code and
  balance) is never shown. The big menu and the room boards stay yours alone. You see others'
  tablets once you have taken your own tablet out one time, and still after you put it away. A page
  shows from 8 m and goes away past 10 m, so it does not flicker at the edge.
- **Settings** (on the bot menu, and bottom right of the big menu), three tabs. Moving: grab handles
  on or off, compass or look buttons, handle axes, snapping, where the menu opens, button buzz, and
  whether a closed fist presses buttons. Look: theme (Night, Slate, Forest, Ember, Ocean, Plum),
  accent colour, panel brightness and the tablet's text colour. Room: the floor, walls and sky around
  the control room, board size, map screen size, hidden boards and the layout. Saved on your PC, and
  everything redraws at once. Every player with client 1.9 gets the Settings row.
- **Saved strings** (on Spawn, owner only by default): save what you hold or the next item you pick
  up, then spawn it at you, mail it to you or spawn it for a player. Client 1.10 adds Add from my
  strings file and Copy to my strings file: `UserData\BotCore.Client\strings.txt`, one
  `name = save string` per line, sent to the bot in pieces.
- **Commands**: every bot command as a form. Options are picked from lists: online players,
  items (in your hands, recent, shop, sell list, A to Z), numbers, choices.

Buttons that do something you cannot undo need two taps. Home goes back to the bot menu. Tap the
bubble again to put the tablet away.

The bubble does not show on servers without BotCore.Server, or when your roles open no page there.
It turns grey while the bot is not connected. The client needs no Discord link: the server already
knows who you are.

The big menu needs BotCore.Client 1.7 and BotCore.Server 1.7. With an older half the Spawn page says
which one to update. Handles, compass buttons, Settings and the sky control room need BotCore.Client
1.8 and bot 2.5. The boards on the walls, the look settings and seeing others' tablets need
BotCore.Client 1.9; the room's guard, its server floor and seeing others' tablets need BotCore.Server
1.8 and bot 2.6. The strings file rows need BotCore.Client 1.10 and bot 2.8; the server stays 1.8.

The item pictures in the menu come from Hazy's Item List, a community sheet, used with Hazy's OK. A client built with
`-NoIcons` shows a letter for every row instead.

## The bot tablet

`UserData\BotCore\tablet.txt` on the server says who sees each page. BotCore writes it on the
first start:

```
shop = everyone
sell = everyone
me = everyone
plots = everyone
actions = everyone
players = owner, admin, moderator
spawn = owner
kits = owner
move = owner, admin
cleanup = owner, admin, moderator
server = owner, admin
commands = owner, admin
blocked =
room = owner, admin, moderator
```

`room` says who may be in the control room above the map. Anyone else inside its radius is moved out
by the server, then kicked. With no `room` line the room follows the `players` line.

What is on Players, Spawn, Kits, Move, Cleanup and Server works for anyone who sees the page. Kits (1.12) saves what
you carry as a kit and your stats as a buff (named for you, or typed), and gives, applies or renames them; a `tablet.txt` from before 1.12 has no
`kits` line, which means `owner`. Commands uses the
same rules as Discord: the role `owner` counts as the bot owner, `admin` as a Discord admin, and a
player who used `/link` also brings what their Discord roles were granted. An old `admin = ...` line
from 2.2 is read as `players`.

Use `everyone`, `nobody`, or role names from the Server launcher's Edit Roles (TavernLib's
`users.json`), split by commas. `!name` on a line keeps one player off that page whatever their
roles, for example `shop = everyone, !griefer`. `blocked = ` takes names and roles and turns the
whole tablet off for them: no bubble, and every request is refused. `botcore tablet block <name>`,
`/tablet block` and the Block tablet button on the Players page all edit that line. Saved changes and role changes reach players within a few seconds,
no restart needed. Roles need a TavernLib with the roles API (1.5.3 or newer). Without it only pages
set to `everyone` show.

The tablet needs the bot (2.3.0 or newer) connected to the server. Purchases, sales, kicks, bans and
teleports go through the same code as the Discord commands, with the same rules and limits. Admin
actions are written to the bot's audit log as `<name> (in game)`.

## Console commands it adds

- `botcore version`
- `botcore user <name or id>`: `online <id> <name>`, `offline <id> <name>` or `unknown`
- `botcore take <player> <item> <max> [count|take] [all|hands|belt] [any|none|material]`: count or
  remove carried items, answers `count <n> <refused>` or `taken <n> <refused>`. A max of 0 means no
  limit
- `botcore carried <player> <item> [all|hands|belt]`: carried items split by material, answers
  `carried <refused> Oak=2|Redwood=1`, or `-` for none
- `botcore startfile`: the file where this server recorded how it was started, for `/boot`. It holds
  the launch tokens, so keep it private like `startServer.bat`
- `botcore ground <x> <z> <from height>`: the height of the ground under a point, answers
  `ground <y>` or `none`
- `botcore stack <item>`: how many of an item the game puts in one pouch, answers `stack <n>`, or
  `single` when it does not stack
- `botcore sweep near <player> <meters> [count|run]`: loose ground items around a player, counted
  or removed. Held, docked, mounted and protected items never count, nor a tablet someone summoned
- `botcore near <player> [meters] [max]`: things near a player that can be moved, nearest first,
  one per line as `<id> <prefab> <meters> <name>`. Players, held and docked items and tablets are
  left out
- `botcore tablet status`: players with the tablet, their client version, roles and pages
- `botcore tablet block <name>`, `botcore tablet unblock <name>`, `botcore tablet blocked`: the
  `blocked =` line of `tablet.txt`
- `botcore tablet roles <player>`: the TavernLib roles of an online player, for job role prices
- `botcore tablet mirror <name> [roles]`: a test that shows a player their own tablet page beside it
  the way a viewer with those roles sees it (`-` for none); `botcore tablet mirror off` stops it
- `botcore room show`: where the control room is, its guard, who is inside and the last moves and
  kicks
- `botcore room set <x,y,z> [radius]`, `botcore room guard on|off`, `botcore room clear`: the room's
  floor and guard. The bot sets these when it connects and when `/tablet room` changes them, and the
  server keeps them in `UserData\BotCore\room.txt`
- `botcore move <player> <x,y,z|area:<name>|player:<name>> [seconds] [fence] [tag]`: a server move
  that holds the player there (8 s by default, 1 to 60). With a plot as the fence the hold lasts
  while that player's game still shows them inside it. `botcore moves` lists the holds
- `botcore show bell <seconds> <text>` and `botcore show count <seconds> <text>`: ring the bell and
  show a banner to players with BotCore.Client 1.13; `{t}` in a count is the time left. The answer
  lists the other players as `plain <name>`, so the bot can send them the game's own message
- `botcore show fireworks <hall|x,y,z|player:<name>> [seconds] [bursts]`: fireworks, 5 to 120 s
- `botcore show ping <viewer> <target> [seconds]`: a beam over the target only the viewer sees, 0
  takes it away; `botcore show status` lists the last ones
- `botcore plot begin|add|staff|rules|commit`: the bot's plots, kept in `UserData\BotCore\plots.txt`;
  `botcore plot show [x,y,z]` and `botcore plot where <player>` show them
- `botcore icons set <name> [job] [staff]|clear|show`: the icons beside players' names;
  `botcore icons pic|pics|forget`: the pictures the bot sends, kept in `UserData\BotCore\icons`
- `botcore tablet hello` and `botcore tablet answer`: the bot's side of the tablet
- `botcore heal`, `botcore stats`, `botcore sweep count|run`: older helpers. The bot does not use
  them; it uses TavernLib's stat commands and the game's own `wacky destroy-free` instead.

The tablet uses network message 155 and the console events `BotCoreTablet`, `BotCoreRoom`,
`BotCoreMove` and `BotCorePlot`.

## Inventory backups

BotCore.Server backs up each player's belt and bag when they join, when they leave and every 15
minutes, but only when something changed. Backups are kept in `UserData\BotCore\inventory\<name>`,
up to 40 per player and 30 days, never fewer than the newest 5. It stays off when TavernPanel is
loaded or the file `UserData\BotCore\inventory-off.txt` exists. Every answer is one line of JSON.

- `botcore inv status`: on or off, and how many backups, players, bytes and queued restores
- `botcore inv read <player>`: the belt and bag, from the newest backup when the player is offline
- `botcore inv backup <player> [reason]`: back up an online player now
- `botcore inv backups <player>`: the player's backups, newest first
- `botcore inv show <player> <file>`: one backup
- `botcore inv restore <player> <file>`: put the belt and bag back from a backup, after a
  `before-restore` backup. For a player who is offline it waits for their next join
- `botcore inv unqueue <player>`: drop a restore that is waiting, and any slot changes that wait
- `botcore inv set <player> <belt|bag> <slot> <sub|none> <hash|clear> [count] [expect]` (1.12): put an
  item in one slot or clear it, after a `before-edit` backup. `expect` is what the slot must hold
  now (`any`, `empty` or a hash), or nothing is written. Waits for the next join when offline
- `botcore inv move <player> <where> <slot> <sub> <toWhere> <toSlot> <toSub> [expect a,b]` (1.12): move
  an item to another slot, or swap the two when both are full
- `botcore inv edits <player>`: the slot changes waiting for an offline player

## Whitelist (1.12)

While it is on, a player who is not on the list and has none of the pass roles is disconnected as they
join, before they load in. Players online when it is turned on stay. The bot keeps the list and sends it;
it lives in `UserData\BotCore\whitelist.txt`.

- `botcore whitelist status`: on or off, names, pass roles, refused since start, the last refusals
- `botcore whitelist set on|off`, `botcore whitelist names "a|b"`, `botcore whitelist pass "owner|admin"`
- `botcore whitelist say "<text>"`: the reason written in the server log for each refusal (the game shows players none)
- `botcore whitelist check <name>`: `listed` or `not-listed`

## Build it yourself

You need Windows, the game with TavernLauncher's server files (MelonLoader), and the .NET
Framework 4 compiler that ships with Windows.

```
.\build.ps1 -Game "C:\path\to\A Township Tale"
```

Both DLLs land in `botcore\bin`. `-Only server` or `-Only client` builds one of them.

The client embeds the item pictures from `botcore\client\icons.pack` when that file is there.
`make-icons.py` makes it from a folder of `<prefab hash>.png` pictures with an `index.json`
(`py -3 make-icons.py <folder> client\icons.pack`, needs Pillow). `-NoIcons` builds the client
without pictures.

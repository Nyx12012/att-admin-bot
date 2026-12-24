# ATT Admin Bot

A Discord bot for running your own A Township Tale server. It talks to the server's console, so
you can moderate, help players, change settings and keep the world tidy from Discord instead of
typing console commands.

It works with any server that runs TavernLib (the normal TavernLauncher setup, on Windows or the
Linux docker kit). Nothing extra has to be installed on the server. One optional server mod,
BotCore, adds coins, mail, the shop and selling.

Setup takes about ten minutes: see [SETUP.md](SETUP.md).

## What it does

**Ground cleanup.** Items like Spriggull feathers, raw drumsticks, bones, rocks and sticks pile up
and slow a server down. Cleanup rules remove them on a timer.

- Ready made rules (`/cleanup preset`): spriggull, rocks, cave, trees, mushrooms, rusty, scraps.
  Or make your own from any items.
- Only loose items go. Anything held, in a bag, on a belt or in a storage slot (storage chests,
  racks, docks) stays, because the bot uses the game's own clean up of free items. Items set
  down on a shelf, a table or inside an open crate have no slot, so they count as loose: keep
  them out of your rules or store them in slots.
- Every new rule starts in preview mode: it counts and reports, and deletes nothing until you
  switch it to live.
- Optional: only clean when more than a number of items are lying around, and an in game
  warning before each cleanup (off by default).
- `/cleanup decay` changes the game's own rot speed for every loose item.

**Moderation.** Kick, ban for a time or forever (banned players are kicked when they join),
on screen messages to one player or everyone, repeating announcements, and a log channel for
joins, leaves, deaths, bans and setting changes. A live "who is online" message keeps itself up
to date. Reports made on the in game tablet are posted to Discord.

**Players.** Player info, inventory and stats, teleports (to a player, a named spot, saved
locations or coordinates), summon, homes, kill, heal, god mode, stats, spawning items, item kits
and saved buffs. Players can link their Discord account to their in game name.

**World and server.** Time of day, every server setting (PVP, drop on death, respawn time, player
limit, decay and more), save and backup, festivals, refilling overworld chests, fixing a stuck
smelter or chisel deck, filling community boxes, regrowing forests and regenerating caves.

**Plots.** Claim chunks for a player, by standing there or from a list. Anyone who is not the owner
or trusted is sent out to the Town Hall, or only warned if you pick that. `/plot exit` sends one plot
or every plot somewhere else. Plot owners manage their own trusted list. Linked Discord admins can
always enter. `/plot why` shows exactly why a player is or is not allowed. With BotCore.Server 1.10
the server itself moves intruders out the moment they step in and keeps them outside, so a modded
game that ignores teleports still cannot walk in. Anything a stranger takes from a plot is put back
the way GrabGuard refuses a grab; players with the Owner game role may take things anywhere
(`/plot bypass`), and `/plot items` turns it off or on. Someone already inside when a plot is made, or
when their trust is taken, stays until they walk out but cannot take anything. Owners and trusted
players who walk out of their plot are sent to the Town Hall too, so nobody is stranded far from
town; `/plot leave` turns that off.

**What plot owners may change.** Admins pick, per server, what a regular plot owner may change on their
own plot: members, private or open, the sign, the arrival spot, grow and shrink, and rename. The defaults
keep members, mode, sign and arrival on, grow, shrink and rename off. `/plotrights show|set`, or on the
bot tablet under Plots, Rules for every plot. Admins and staff always change everything. `/plotrename`
renames a plot, and so does typing its new name on the tablet. Owners may use `/plot mode` while private
or open is on for them; turning a plot off stays with admins.

**Whitelist (BotCore.Server 1.12).** `/whitelist add|remove|list|on|off`. While it is on, only players on
the list may join; game roles owner and admin always may, and `/whitelist pass` adds more roles. The
server refuses everyone else as they join, before they load in: the game sends them back to its menu
and shows them no reason, so tell them yourself. Anyone already online who stops passing is sent out
within a second: when the whitelist goes on, when their name comes off the list, or when they lose a
game role that passed. On an older BotCore.Server the bot kicks them a few seconds after they join
instead, and only then.

**Plot signs (BotCore.Client 1.12).** Each plot with an arrival spot gets a wooden sign. Touching it
opens the plot's panel: the owner trusts friends, moves the sign and the arrival spot, and switches
items or eject; staff also get the exit, edit, delete and the rules for every plot. While the bot
tablet is open, chunk borders show around you like a builder's grid, with your plot's walls green,
plots you are trusted on gold and others red.

**Feels like the game (BotCore.Server 1.11, BotCore.Client 1.13).** Every move the bot makes plays
the game's own teleport effect and sound where the player leaves and where they land, for everyone
nearby. Walking into a plot plays a soft chime and shows its name on a small sign. Announcements ring a
bell and show a banner; players without the client mod see the game's own message instead.
`/schedule restart` restarts the server at a time, once or every day: a bell 5 minutes before and a
countdown banner for the last minute. `/event fireworks` puts fireworks over the Town Hall or a
player. Admins can tap Ping on a player in the tablet or the control room: a beam stands over that
player that only the admin sees.

**Crash watch.** When the bot runs on the same PC as the game server, it watches the server's
process. A crash is logged with how long the server was up, and the bot starts it again after 10
seconds; after 3 crashes in 10 minutes it stops trying and says so. `/boot` and `/restart` never start
a second copy while one is running or still loading, and two copies found at once are reported, never
closed for you. `/crashwatch status` shows what the bot sees; `/crashwatch autorestart` turns the
restart off. A server closed outside the bot (the console's `quit`) counts as a crash.

**Plot tree.** On by default at chunk 17-34: anyone with a plot who walks into that chunk is sent to
their plot, everyone else is left alone. `/plot tree` changes the chunk or turns it off. Each plot has
an arrival spot, which fills in the first time its owner walks in, or you set it with `/plot spawn`.

**Chunks.** `/chunk show` marks the border of your chunk for a few minutes: graves with a beam of
light at the corners, lamp posts along the sides. Nobody can pick them up. `/chunk watch` shows the
chunk and plot name on screen when you cross a border.

**Shop and selling (needs BotCore).** List items with prices and categories, and players buy with
their ATM coins from Discord. Items arrive in the mailbox. You can also sell Discord roles. Set what
the bot pays for items, and players sell what they carry with `/sell item`. They see the offer and
confirm first. `/sell item goods:everything` (or Everything I carry at the top of the tablet's Sell
page) sells all they carry that the bot buys at once: in their hands, on the belt, in the backpack and
inside any bag or pouch in those, however deep. Bags and anything else that holds items are never sold,
and what the bot does not buy stays where it is. It needs BotCore.Server 1.12.0. Prices can depend on the wood or metal: `/sell add` with a `material` sets one price
for Redwood and another for Oak, and `/sell item` pays each piece by what it really is. `/shop add`
sells one wood or metal the same way. `/sell edit` changes only the price or only the daily limit of
one item, and `/sell daily` sets the daily limit of every item at once (or only of the items at one
limit, with `was`). Daily limits are optional, and a sell price at or above the
shop price is refused so nobody can print coins. Nothing is bought, sold or withdrawn within 15 m of an ATM. Change that with `/shop atmdistance`.
Bought and mailed stacks arrive in pouches, one per full stack, the way the game's own mail does it.

**Job roles.** `/shop rate` gives a Discord role or a role from the Server launcher its own prices,
in percent: a Miner could buy at 90% and sell at 120%. Pick an item to change only that item, for
example a Lumberjack who sells wedges at 150% while everything else keeps its price. Run it once per
item. A player with several roles gets the best buy price and the best sell price among the rates
that match the item. Selling never pays more than that player would pay
to buy the same item, so no role can print coins. Discord roles count once the player used `/link`.

**Job items.** `/shop only` sells an item to one job only: a Hunter sees the hunting bow in the shop,
everyone else does not. Pick a Discord role, a role from the Server launcher, or both; a player with
any of them can buy it. `/shop add` takes the same `role` and `gamerole` options when you add the
item, and changing the price later keeps the role. `/shop only` with `remove` takes a role off, or
with no role opens the item to everyone again. `/sell only` and `/sell add` do the same for the sell
list, so only a Hunter can sell hides to the bot. `/shop list` and `/sell list` show every item with
the job it is for; the tablet and `/shop menu` show each player only what their roles can buy.

**The bot tablet in game (needs BotCore).** Players with the `BotCore.Client.dll` mod get a Bot Menu
bubble on the quick access wheel. It opens your bot on their tablet. Every player gets Shop, Sell,
Me (coins, withdraw, a code to link Discord, stats) and their own Plots (trust friends, pick a main
plot, set the arrival spot). Staff get Players (bring, go to, heal, freeze, kick, ban, kill, god
mode, inventory and more), Plots (list, create where you stand, edit, delete), Cleanup (count then
clear loose items near you, destroy the next items you pick up, show the code of what you pick up,
run a cleanup rule), Server (time, save, restart, festivals), Spawn (items, kits and saved strings,
with an item picker) and Commands: every bot command gets a form with pickers for players, items, numbers and
choices, under the same rules as on Discord. Only commands that need typed text stay on Discord.
You choose which roles see each page, and a player whose roles open no page never sees the bubble.
No Discord link is needed in game.

**Actions.** `/cc tablet` puts a console kit on the tablet as a button for the Discord or game roles
you pick, with a cooldown. It runs on the player who taps it, or on a player they pick. Players only
get what you set up.

**Alchemy.** Build your own recipes for your server. Put items in the front pockets, in order or not,
and either bring your hands together or just wait. A recipe can run up to 5 console commands, give
items or a buff, use up the items, have a cooldown, work only for named players, and hit everyone in
the chunk. In commands, `{player}` is who it runs on and `{caster}` is who fired it. `/alchemy hold`
gives a buff for as long as someone carries an item, or one exact item from a save string.
`/alchemy edit` changes a saved one without making it again.

**Fun.** Smite, fling, featherweight, no hunger, clarity, forge all, hearts, spriggull drops,
meetings and surprises. Kill and death leaderboards and time online with `/stats` and `/playtime`.

**Admin tools.** Button panels, console kits, spawning from save strings, looking into chunks and
resetting them, removing one item from the ground, and posts as the bot.

**Saved strings.** A save string is the game's own text for one exact item and what is inside it: a
bag with its contents, a forged tool, a cooked meal. `/string save` keeps one under a name,
`/string hold` saves what a player holds, and `/string spawn` and `/string mail` make it again by name
(or from a pasted string, as before). On the tablet, Spawn has Saved strings: Save what you hold (or
the next item you pick up), then Spawn at me, Mail to me or Spawn for a player. With BotCore.Client
1.10 you can also keep strings in a file on your own PC, `UserData\BotCore.Client\strings.txt`, one
`name = save string` per line: Add from my strings file sends them to the bot, and Copy to my strings
file writes a saved one into it, so a string saved on one server works on another. Owner only by
default, like `/string`.

**Raw console.** `/cmd` sends any console command. It is owner only unless you grant it.

**Web panel.** The bot serves an admin panel in your browser: buttons for the usual server jobs, the
console for the owner, an audit of everything done, and the inventory page. `/panel` gives you a sign-in
link that works once, within 10 minutes, and keeps you signed in for 12 hours. The owner (and anyone in
`BOT_OWNER_IDS`) gets everything; Administrators, or roles granted `panel.admin` with `/permissions`, get
the buttons and the inventory page; roles granted `panel` can read and back up inventories but not put
one back. It listens on `127.0.0.1:18791`, this PC only; set `PANEL_HOST` to a LAN or Tailscale address to
reach it from another device (never an open address), `PANEL_PORT` to move it, `PANEL=off` to turn it off.
If the game server runs the TavernPanel mod, that panel wins and `/panel` asks it for your link.

**Inventory backups.** With BotCore.Server 1.11, every player's belt and bag are backed up when they join,
when they leave and every 15 minutes, only when something changed: one small file each, kept 30 days and
at most 40 a player. The inventory page shows a player's items now (offline players from their last
backup), their backups, and what putting one back would change. Putting one back asks you to confirm, and
first saves what they carry now, so you can undo it. For an offline player it waits until they join.

**Inventory editing (BotCore.Server 1.12).** Admins press Edit on any belt or bag slot in the inventory
page: pick an item from the list with pictures, set a count, save or clear it, or drag one slot onto
another to move or swap. A backup is taken before every change, and nothing is written if the slot
changed since the page loaded. Offline players get the change when they next join.

## Permissions

- The Discord server owner and anyone in `BOT_OWNER_IDS` can use everything.
- Members with the Administrator permission can use the admin commands.
- `/boot`, `/shutdown` and `/restart` are for admins. Grant `/boot` to a role if your members should
  be able to start the server.
- Owner only by default: `/bot`, `/cmd`, `/cc`, `/string`, `/spawn`, `/unspawn`, `/kit give`, `/mail`, `/atm add|take|set`,
  `/alchemy create|hold|edit|delete|toggle|test`, `/report action|clear`, `/chunks wipe`,
  `/settings set`, `/world`, `/permissions`. These can run anything on your server, so grant them
  with care.
- `/permissions grant` lets any role or member use a command, or one subcommand like
  `cleanup.run`. A grant for a whole command leaves out its owner only subcommands: grant
  those by name, like `kit.give`.
- Everyone can use `/players`, `/status`, `/help`, `/link`, `/shop list|menu|buy`,
  `/sell list|item`, `/balance`, `/withdraw`, `/stats`, `/playtime`, `/chunk` and their own plot's
  trust list and arrival spot.

Every admin action is written to `data/audit/` and, if you pick a channel, posted to Discord.

## BotCore (optional)

The game's coin and mailbox commands look players up on Alta's old servers, which are gone.
BotCore.Server is a small server mod that answers those lookups, which turns on `/atm`, `/mail`, `/shop`,
`/sell`, `/balance` and `/withdraw`. It also removes sold items safely from a player's hands, belt,
bag and the pouches clipped to it, reads what wood or metal they are made of, tells the bot where the ground is for
`/chunk show`, records how the server was started so `/boot` can start it again, and backs up every player's
inventory for the web panel.
On Windows it also starts the bot together with the game server: drop the bot into `UserData`
under any folder name, fill in `.env`, and the first server start installs what it needs (Node.js
too, when the PC has none) and starts it. BotCore.Client is the players' half: the bot tablet, and
for staff a big menu in front of them to spawn any prefab or item (with pictures) and to move things. See
[botcore/README.md](botcore/README.md). Without BotCore everything else works.

## Adding icons

The bot can show one icon beside each player's name. No pictures come with it, so you add your own.

You need BotCore.Server 1.10 or newer on the server. Players see the icons with BotCore.Client 1.12 or
newer; they do not install the pictures, the server sends them.

1. Start the bot once. It makes the folder `data/icons`.
2. Put your pictures in that folder. Each one is:
   - a PNG, square, 128 x 128 is a good size (a see-through background works)
   - 64 KB or smaller
   - named with small letters, numbers and `_` only, 24 at most, like `miner.png` or `head_cook.png`
3. Wait 10 seconds, then make the icon and say who gets it:
   - everyone with a Discord role: `/icons set picture:miner role:@Miner` (they need `/link`)
   - everyone with a game role: `/icons set picture:helper gamerole:moderator kind:staff`
   - one player, no role needed: `/icons give player:Alice icon:miner`
4. Turn on player names in the game to see them. A new picture can take up to 2 minutes to show.

An icon is a job icon or a staff icon, and a player shows one: staff first, else their job. Pictures
named `admin`, `headadmin`, `owner`, `serverhost` or `dev` start as staff and all others as job. Set
`kind:` to choose yourself.

To change a picture, put a new PNG with the same name in the folder. To remove one, delete the file.
A server can use 40 pictures and 25 icons. `/icons list` shows your icons, the pictures the bot found
and where the folder is; `/icons who`, `/icons take`, `/icons hide` and `/icons remove` do the rest.

Only use pictures you made or may share: every player on the server gets a copy.

## Commands

| Command | What it does |
|---|---|
| `/setup` | Channels for logs, the online list, cleanup reports, tablet reports and the audit log. `/setup auto` makes them all, `/setup logchannel` gives one kind of log its own channel |
| `/permissions` | Let roles or members use commands |
| `/status`, `/players` | Server health and who is online |
| `/l` | Numbers the players online (admins). Every player option takes that number, the name, or an @mention of a member who used `/link` |
| `/cleanup` | Ground cleanup rules, preview, run, warning, threshold, decay |
| `/kick`, `/ban` | Kick, timed or permanent bans |
| `/whitelist` | Only listed players may join while it is on |
| `/message`, `/announce` | On screen messages, repeating announcements with a bell, `/announce now` for one right away |
| `/player` | Info, inventory and stats of an online player |
| `/tp`, `/location`, `/home` | Teleports, saved spots, respawn points |
| `/kill`, `/heal`, `/godmode`, `/stat`, `/buff` | Health and stats |
| `/spawn`, `/unspawn`, `/kit`, `/mail`, `/atm`, `/string` | Items and coins. `/unspawn` takes back your last spawn from the last 10 minutes |
| `/tablet` | Turn the in-game tablet off or back on for one player, list who it is off for |
| `/shop`, `/sell`, `/balance`, `/withdraw` | The shop, selling to the bot, job role prices, coins |
| `/alchemy` | Your own item recipes and carried item buffs |
| `/time`, `/settings`, `/save`, `/festival`, `/world` | The world and the server |
| `/boot`, `/shutdown`, `/restart` | Start, close or restart the game server from Discord |
| `/panel` | A one-time sign-in link to the web panel: buttons, console, audit and inventory backups |
| `/crashwatch` | What the bot sees of the server process, the last crashes, auto restart on or off |
| `/schedule` | Restarts at a time or after some minutes, once or daily, with a bell and a countdown |
| `/event` | Fireworks over the Town Hall or a player (seen with BotCore.Client 1.13) |
| `/bot` | Stop or restart the Discord bot itself |
| `/plot`, `/chunk` | Land claims, the plot tree, chunk markers |
| `/plotrights`, `/plotrename` | What plot owners may change, renaming a plot |
| `/icons` | One icon beside each player's name, staff first, else their job, by Discord role, game role or player; you add the pictures, see [Adding icons](#adding-icons) (seen with BotCore.Client 1.12) |
| `/despawn`, `/despawnmenu`, `/wipe`, `/chunks` | Remove one item from the ground, look into or reset a chunk |
| `/report` | What happens on a tablet report |
| `/stats`, `/playtime`, `/autobuff` | Leaderboards, time online, a buff on every join |
| `/controlpanel`, `/cc`, `/items`, `/say`, `/embed`, `/poll` | Buttons, console kits (and tablet actions), item codes, posts |
| `/fun` | Smite, fling and friends |
| `/link` | Link Discord accounts to in game names |
| `/purge` | Delete recent messages in a channel |
| `/cmd` | Raw console command |
| `/help` | Everything above, inside Discord |

## Good to know

- The bot must reach the server's console on port 1760. Run it on the same machine, or over a
  VPN or SSH tunnel. Never open port 1760 on your router: the console token gives full control.
- Items only exist near players, so a cleanup only sees what is loaded around someone online.
- Bans are kept by the bot. Keep the bot running, or also add the player to the blacklist in the
  Server launcher.
- With BotCore.Server 1.9 every move the bot makes (`/tp`, plots, the tablet) is a server move that
  holds the player a few seconds. Older servers use the game's teleport, and coordinate teleports
  there briefly move the player's home point and then put it back.
- Reports made on the tablet only reach the bot on servers running TavernEssentials. The game itself
  never sends them.
- Selling a stack takes the whole amount you confirm. A bag with something inside cannot be sold.
- A carried item buff can last up to 15 seconds after letting go.
- If a purchase or sale stops halfway, `/shop pending` lists it. Nothing is paid twice on its own.

## Licence

MIT

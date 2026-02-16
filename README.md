# Trello Workspace Activity Monitor

Console-application that monitors member activity across all boards in a Trello workspace and sends a weekly report to a Telegram group/channel.

## What it does

1. Retrieves all boards from a Trello workspace
2. Collects all members (including guests) across those boards
3. Tracks each member's last activity date
4. Identifies inactive members (no activity in 7+ days)
5. Sends the report to a Telegram group/channel via Bot API

## Prerequisites

- Docker and Docker Compose on the server
- A Trello API key and token
- A Telegram bot (created via @BotFather)

## Step 1: Get Trello API credentials

1. Go to https://trello.com/power-ups/admin
2. Create a new Power-Up (or use an existing one)
3. Copy the **API Key**
4. Generate a **Token** using the link on the same page
5. Note down your **Workspace ID** (the short name from the URL, e.g. `cbackenddev`)

## Step 2: Create a Telegram bot and get chat ID

1. Open Telegram and message [@BotFather](https://t.me/BotFather)
2. Send `/newbot` and follow the instructions
3. Copy the **Bot Token** (e.g. `123456:ABC-DEF...`)
4. Add the bot to the target group or channel
5. **Important:** Make the bot an admin of the group/channel (required to send messages)
6. Send any message in the group
7. Open in your browser:
   ```
   https://api.telegram.org/bot<YOUR_BOT_TOKEN>/getUpdates
   ```
8. Find `"chat":{"id":-100XXXXXXXXXX}` in the response — this is your **Chat ID** (negative number for groups)

## Step 3: Clone the repository on the server

```bash
ssh your-server
git clone <REPOSITORY_URL> /opt/trello-monitor
cd /opt/trello-monitor
```

## Step 4: Create the `.env` file

```bash
nano .env
```

Add:

```
TRELLO_KEY=your_trello_api_key
TRELLO_TOKEN=your_trello_api_token
TELEGRAM_BOT_TOKEN=your_telegram_bot_token
TELEGRAM_CHAT_ID=-100XXXXXXXXXX
TRELLO_WORKSPACE_ID=cbackenddev
```

Secure the file:

```bash
chmod 600 .env
```

## Step 5: Test manually

Build and run the container:

```bash
bash run-trello-monitor.sh
```

You should see console output with member activity data, and a formatted report should appear in your Telegram group.

## Step 6: Set up the cron job

```bash
crontab -e
```

Add this line:

```
0 9 * * 1 /opt/trello-monitor/run-trello-monitor.sh >> /var/log/trello-monitor.log 2>&1
```

This runs the monitor **every Monday at 09:00 UTC**.

## Step 7: Updating

When you need to update the application:

```bash
cd /opt/trello-monitor
git pull
```

The next cron run (or manual `bash run-trello-monitor.sh`) will automatically rebuild the Docker image with the latest code.

## Environment variables reference

| Variable              | Required | Description                                      |
|-----------------------|----------|--------------------------------------------------|
| `TRELLO_KEY`          | Yes      | Trello API key                                   |
| `TRELLO_TOKEN`        | Yes      | Trello API token                                 |
| `TELEGRAM_BOT_TOKEN`  | Yes      | Telegram bot token from @BotFather               |
| `TELEGRAM_CHAT_ID`    | Yes      | Target chat/group/channel ID                     |
| `TRELLO_WORKSPACE_ID` | No       | Trello workspace short name (default: `cbackenddev`) |

## Troubleshooting

**Bot doesn't send messages:**
- Make sure the bot is added to the group and has admin rights
- Verify the `TELEGRAM_CHAT_ID` is correct (must be negative for groups)
- Check `/var/log/trello-monitor.log` for errors

**Docker build fails:**
- Make sure Docker and Docker Compose are installed: `docker --version && docker compose version`
- Check that the `.env` file exists in the project root

**Cron not firing:**
- Verify with `crontab -l` that the job is saved
- Check system logs: `grep CRON /var/log/syslog`

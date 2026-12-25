package com.hachihi.networkscanner.core

import kotlinx.coroutines.Dispatchers
import kotlinx.coroutines.withContext
import org.json.JSONObject
import java.io.DataOutputStream
import java.net.HttpURLConnection
import java.net.URL
import java.net.URLEncoder

/**
 * Real outbound alert integrations: Telegram Bot API, Generic Webhook (Slack/Discord/Mattermost/Google Chat),
 * and Slack Bot file upload (files.getUploadURLExternal + files.completeUploadExternal).
 * Never logs secrets or tokens.
 */
object NotificationSender {

    suspend fun sendTelegram(botToken: String, chatId: String, text: String): Result<String> =
        withContext(Dispatchers.IO) {
            runCatching {
                require(botToken.isNotBlank() && chatId.isNotBlank()) { "Telegram Bot Token & Chat ID required" }
                val encodedToken = botToken.trim()
                val conn = (URL("https://api.telegram.org/bot$encodedToken/sendMessage").openConnection() as HttpURLConnection).apply {
                    requestMethod = "POST"
                    doOutput = true
                    connectTimeout = 6000
                    readTimeout = 6000
                    setRequestProperty("Content-Type", "application/json; charset=UTF-8")
                }
                val body = JSONObject()
                    .put("chat_id", chatId.trim())
                    .put("text", text)
                    .toString()
                try {
                    conn.outputStream.use { it.write(body.toByteArray(Charsets.UTF_8)) }
                    val code = conn.responseCode
                    if (code in 200..299) "Telegram OK ($code)"
                    else error("Telegram HTTP $code")
                } finally {
                    conn.disconnect()
                }
            }
        }

    suspend fun sendWebhook(webhookUrl: String, title: String, message: String): Result<String> =
        withContext(Dispatchers.IO) {
            runCatching {
                val url = webhookUrl.trim()
                require(url.startsWith("https://") || url.startsWith("http://")) { "Valid Webhook URL required" }
                val formatted = "*$title*\n$message"
                val json = JSONObject().apply {
                    put("text", formatted)     // Slack / Mattermost / Google Chat
                    put("content", formatted)  // Discord
                }.toString()
                val conn = (URL(url).openConnection() as HttpURLConnection).apply {
                    requestMethod = "POST"
                    doOutput = true
                    connectTimeout = 6000
                    readTimeout = 6000
                    setRequestProperty("Content-Type", "application/json; charset=UTF-8")
                }
                try {
                    conn.outputStream.use { it.write(json.toByteArray(Charsets.UTF_8)) }
                    val code = conn.responseCode
                    if (code in 200..299) "Webhook OK ($code)"
                    else error("Webhook HTTP $code")
                } finally {
                    conn.disconnect()
                }
            }
        }

    suspend fun sendSlackCsv(
        botToken: String,
        channelId: String,
        fileName: String,
        csvContent: String,
        initialComment: String
    ): Result<String> = withContext(Dispatchers.IO) {
        runCatching {
            require(botToken.isNotBlank() && channelId.isNotBlank()) { "Slack Bot Token & Channel ID required" }
            val bytes = csvContent.toByteArray(Charsets.UTF_8)

            // Step 1: getUploadURLExternal
            val step1Url = "https://slack.com/api/files.getUploadURLExternal?filename=" +
                URLEncoder.encode(fileName, "UTF-8") + "&length=${bytes.size}"
            val c1 = (URL(step1Url).openConnection() as HttpURLConnection).apply {
                requestMethod = "GET"
                connectTimeout = 7000
                readTimeout = 7000
                setRequestProperty("Authorization", "Bearer ${botToken.trim()}")
            }
            val resp1 = try {
                c1.inputStream.bufferedReader().use { it.readText() }
            } finally {
                c1.disconnect()
            }
            val j1 = JSONObject(resp1)
            if (!j1.optBoolean("ok")) error("Slack error: ${j1.optString("error", "unknown")}")
            val uploadUrl = j1.getString("upload_url")
            val fileId = j1.getString("file_id")

            // Step 2: Upload raw CSV bytes
            val c2 = (URL(uploadUrl).openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                doOutput = true
                connectTimeout = 10000
                readTimeout = 10000
                setFixedLengthStreamingMode(bytes.size)
                setRequestProperty("Content-Type", "text/csv; charset=utf-8")
            }
            try {
                DataOutputStream(c2.outputStream).use { it.write(bytes) }
                if (c2.responseCode !in 200..299) error("Slack upload HTTP ${c2.responseCode}")
            } finally {
                c2.disconnect()
            }

            // Step 3: completeUploadExternal
            val c3 = (URL("https://slack.com/api/files.completeUploadExternal").openConnection() as HttpURLConnection).apply {
                requestMethod = "POST"
                doOutput = true
                connectTimeout = 7000
                readTimeout = 7000
                setRequestProperty("Authorization", "Bearer ${botToken.trim()}")
                setRequestProperty("Content-Type", "application/json; charset=UTF-8")
            }
            val payload = JSONObject()
                .put("channel_id", channelId.trim())
                .put("initial_comment", initialComment)
                .put(
                    "files",
                    org.json.JSONArray().put(
                        JSONObject().put("id", fileId).put("title", fileName)
                    )
                )
                .toString()
            val resp3 = try {
                c3.outputStream.use { it.write(payload.toByteArray(Charsets.UTF_8)) }
                c3.inputStream.bufferedReader().use { it.readText() }
            } finally {
                c3.disconnect()
            }
            val j3 = JSONObject(resp3)
            if (!j3.optBoolean("ok")) error("Slack complete error: ${j3.optString("error", "unknown")}")
            "Slack CSV uploaded"
        }
    }
}

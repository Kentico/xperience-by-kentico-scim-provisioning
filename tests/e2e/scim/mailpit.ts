import { expect, type APIRequestContext } from "@playwright/test";
import { mailpitBaseUrl } from "../shared/config";

interface MailpitSearch {
  messages: { ID: string }[];
}

interface MailpitMessage {
  Text: string;
}

// Waits for the administration's invitation email to `email` in Mailpit and returns the path of its
// registration link (/admin/register?u=...&t=...), then deletes the message.
export async function readInvitationPath(
  request: APIRequestContext,
  email: string,
): Promise<string> {
  const query = encodeURIComponent(`to:"${email}"`);
  let id = "";
  await expect
    .poll(
      async () => {
        const response = await request.get(
          `${mailpitBaseUrl}/api/v1/search?query=${query}`,
        );
        if (!response.ok()) {
          return false;
        }
        const search = (await response.json()) as MailpitSearch;
        id = search.messages[0]?.ID ?? "";
        return id !== "";
      },
      {
        timeout: 60_000,
        message: `No invitation email for ${email} in Mailpit (${mailpitBaseUrl}).`,
      },
    )
    .toBe(true);

  const message = (await (
    await request.get(`${mailpitBaseUrl}/api/v1/message/${id}`)
  ).json()) as MailpitMessage;
  await request.delete(`${mailpitBaseUrl}/api/v1/messages`, {
    data: { IDs: [id] },
  });

  const link = /https?:\/\/\S+\/admin\/register\?[^\s)]+/.exec(
    message.Text,
  )?.[0];
  if (!link) {
    throw new Error(
      `The invitation email has no registration link: ${message.Text}`,
    );
  }
  const url = new URL(link);
  return `${url.pathname}${url.search}`;
}

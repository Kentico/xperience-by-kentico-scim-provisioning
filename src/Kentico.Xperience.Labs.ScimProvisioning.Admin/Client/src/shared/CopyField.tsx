import { useEffect, useState } from "react";
import {
  Button,
  ButtonColor,
  ButtonSize,
  Input,
} from "@kentico/xperience-admin-components";
import "./CopyField.css";

interface CopyFieldProps {
  readonly label: string;
  readonly value: string;
  readonly explanationText?: string;
  readonly copyLabel?: string;
  readonly dataTestId: string;
}

// How long the button shows "Copied" after a successful copy
const copiedResetMs = 2000;

// A read-only value with a copy button (base URL, new token secret).
export const CopyField = ({
  label,
  value,
  explanationText,
  copyLabel = "Copy",
  dataTestId,
}: CopyFieldProps) => {
  const [copied, setCopied] = useState(false);
  const [copyFailed, setCopyFailed] = useState(false);

  useEffect(() => {
    if (!copied) {
      return;
    }
    const timer = window.setTimeout(() => {
      setCopied(false);
    }, copiedResetMs);
    return () => {
      window.clearTimeout(timer);
    };
  }, [copied]);

  const copy = async () => {
    const succeeded = await copyToClipboard(value);
    setCopied(succeeded);
    setCopyFailed(!succeeded);
  };

  return (
    <div className="ScimCopyField" data-testid={dataTestId}>
      <div className="ScimCopyField-input">
        <Input
          label={label}
          value={value}
          readOnly
          explanationText={
            copyFailed
              ? "Copying failed. Select the value and copy it manually."
              : explanationText
          }
          onClick={(event) => {
            event.currentTarget.select();
          }}
        />
      </div>
      <div className="ScimCopyField-button">
        <Button
          label={copied ? "Copied" : copyLabel}
          icon={copied ? "xp-check" : "xp-doc-copy"}
          color={ButtonColor.Secondary}
          size={ButtonSize.M}
          onClick={() => void copy()}
        />
      </div>
    </div>
  );
};

async function copyToClipboard(text: string): Promise<boolean> {
  // The Clipboard API needs a secure context (HTTPS or localhost)
  if (window.isSecureContext && "clipboard" in navigator) {
    try {
      await navigator.clipboard.writeText(text);
      return true;
    } catch {
      // Falls back to the selection-based copy below
    }
  }

  const textArea = document.createElement("textarea");
  textArea.value = text;
  textArea.setAttribute("readonly", "");
  textArea.style.position = "fixed";
  textArea.style.opacity = "0";
  document.body.appendChild(textArea);
  textArea.select();
  try {
    // Deprecated but the only option outside secure contexts
    // eslint-disable-next-line @typescript-eslint/no-deprecated -- fallback for plain-HTTP administrations
    return document.execCommand("copy");
  } finally {
    document.body.removeChild(textArea);
  }
}

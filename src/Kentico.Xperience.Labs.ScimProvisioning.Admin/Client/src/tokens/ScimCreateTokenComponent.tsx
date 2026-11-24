import { useState } from "react";
import {
  type ActionComponentProps,
  usePageCommand,
} from "@kentico/xperience-admin-base";
import {
  Callout,
  CalloutPlacementType,
  CalloutType,
  Dialog,
  Input,
  RadioButton,
  RadioGroup,
  Spacing,
  Stack,
  TextWithLabel,
} from "@kentico/xperience-admin-components";
import { CopyField } from "../shared/CopyField";
import "../styles/tokens.css";
import "./ScimCreateTokenComponent.css";

// The admin renders action components with the backend client properties (UIPages/Tokens/ScimCreateTokenActionComponent.cs)
// spread into the props, next to the ActionComponentProps callbacks (not under componentData)
type ScimCreateTokenProps = Pick<
  ActionComponentProps,
  "unloadComponent" | "onActionExecuted"
> & {
  readonly commandName: string;
};

// ScimTokenListingPage.CreateToken arguments and result
interface CreateTokenArguments {
  readonly name: string;
  readonly expiresInDays: number;
}

interface CreateTokenResult {
  readonly succeeded: boolean;
  readonly error: string | null;
  readonly token: string | null;
  readonly name: string | null;
  readonly expiresAt: string | null;
}

interface CreatedToken {
  readonly token: string;
  readonly name: string;
  readonly expiresAt: string;
}

const expiryOptions = [
  { value: "90", label: "90 days" },
  { value: "180", label: "180 days" },
  { value: "365", label: "1 year" },
  { value: "0", label: "No expiry" },
];

const maxNameLength = 200;

// "Create token" header action of the Tokens listing: a dialog that asks for a name and an expiry,
// then shows the new token exactly once. The secret lives only in this component's state.
export const ScimCreateTokenComponent = ({
  commandName,
  unloadComponent,
  onActionExecuted,
}: ScimCreateTokenProps) => {
  const [name, setName] = useState("");
  const [expiresInDays, setExpiresInDays] = useState("365");
  const [validationMessage, setValidationMessage] = useState<string>();
  const [inProgress, setInProgress] = useState(false);
  const [created, setCreated] = useState<CreatedToken>();

  const { execute: createToken } = usePageCommand<
    CreateTokenResult,
    CreateTokenArguments
  >(commandName, {
    after: (result) => {
      setInProgress(false);
      if (result?.succeeded && result.token) {
        setCreated({
          token: result.token,
          name: result.name ?? name,
          expiresAt: result.expiresAt ?? "",
        });
        return;
      }
      setValidationMessage(result?.error ?? "The token could not be created.");
    },
  });

  const submit = () => {
    const trimmed = name.trim();
    if (trimmed.length === 0 || trimmed.length > maxNameLength) {
      setValidationMessage(`Enter a name of 1 to ${maxNameLength} characters.`);
      return;
    }
    setValidationMessage(undefined);
    setInProgress(true);
    createToken({
      name: trimmed,
      expiresInDays: Number.parseInt(expiresInDays, 10),
    }).catch(() => {
      setInProgress(false);
    });
  };

  // Header actions do not refresh the listing (onActionExecuted only ends the action), so closing after
  // creation reloads the page to list the new token. The secret is gone with this component's state.
  const close = () => {
    onActionExecuted();
    unloadComponent();
    if (created) {
      window.location.reload();
    }
  };

  if (created) {
    return (
      <Dialog
        isOpen
        className="ScimScope"
        headline="Token created"
        headerCloseButton={{ tooltipText: "Close" }}
        onClose={close}
        isDismissable={false}
        minWidth={600}
        confirmAction={{
          label: "Done",
          onClick: close,
        }}
        cancelAction={{ label: "Close", onClick: close }}
      >
        <div className="ScimCreateToken" data-testid="scim-new-token">
          <Stack spacing={Spacing.L}>
            <Callout
              type={CalloutType.FriendlyWarning}
              placement={CalloutPlacementType.OnPaper}
              headline="Copy the token now"
              subheadline="Shown only once"
            >
              The token is not stored and cannot be shown again. Paste it into
              your identity provider's provisioning settings. If you lose it,
              revoke it and create a new one.
            </Callout>
            <CopyField
              label="Bearer token"
              value={created.token}
              copyLabel="Copy token"
              dataTestId="scim-new-token-value"
            />
            <div className="ScimCreateToken-details">
              <TextWithLabel label="Name" value={created.name} />
              <TextWithLabel label="Expires" value={created.expiresAt} />
            </div>
          </Stack>
        </div>
      </Dialog>
    );
  }

  return (
    <Dialog
      isOpen
      className="ScimScope"
      headline="Create token"
      headerCloseButton={{ tooltipText: "Close" }}
      onClose={close}
      isDismissable
      minWidth={600}
      actionInProgress={inProgress}
      confirmAction={{
        label: "Create token",
        inProgress,
        disabled: inProgress,
        onClick: submit,
      }}
      cancelAction={{ label: "Cancel", onClick: close }}
    >
      <div className="ScimCreateToken" data-testid="scim-create-token">
        <Stack spacing={Spacing.L}>
          <Input
            label="Name"
            markAsRequired
            value={name}
            placeholder="For example: Okta production"
            explanationText="Shown in the token list and helps you tell connections apart."
            invalid={validationMessage !== undefined}
            validationMessage={validationMessage}
            onChange={(event) => {
              setName(event.target.value);
            }}
          />
          <RadioGroup
            name="scim-token-expiry"
            label="Expires after"
            value={expiresInDays}
            onChange={setExpiresInDays}
            inline
          >
            {expiryOptions.map((option) => (
              <RadioButton key={option.value} value={option.value}>
                {option.label}
              </RadioButton>
            ))}
          </RadioGroup>
        </Stack>
      </div>
    </Dialog>
  );
};

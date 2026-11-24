import {
  Callout,
  CalloutPlacementType,
  CalloutType,
  Card,
  Headline,
  HeadlineSize,
  InfoCard,
  Spacing,
  Stack,
  TextWithLabel,
} from "@kentico/xperience-admin-components";
import { CopyField } from "../shared/CopyField";
import "../styles/tokens.css";
import "./ScimOverviewTemplate.css";

// Client properties of UIPages/Overview/ScimOverviewPage.cs (ScimOverviewClientProperties)
interface ScimOverviewTemplateProps {
  readonly baseUrl: string;
  readonly modeLabel: string;
  readonly groupsEnabled: boolean;
  readonly managedUsers: number;
  readonly groups: number;
  readonly unmappedGroups: number;
  readonly activeTokens: number;
  readonly lastRequestTime: string | null;
  readonly lastRequestSummary: string | null;
}

// Overview page of the SCIM Provisioning application. Layout follows the design system's
// OverviewPageTemplate (headline, quick tip callout, content cards) and InfoCardGroup (metric row).
export const ScimOverviewTemplate = ({
  baseUrl,
  modeLabel,
  groupsEnabled,
  managedUsers,
  groups,
  unmappedGroups,
  activeTokens,
  lastRequestTime,
  lastRequestSummary,
}: ScimOverviewTemplateProps) => {
  return (
    <div className="ScimScope ScimOverview" data-testid="scim-overview">
      <Stack spacing={Spacing.XL}>
        <Headline size={HeadlineSize.M}>Overview</Headline>

        <Callout
          type={CalloutType.QuickTip}
          placement={CalloutPlacementType.OnPaper}
          headline="Connect your identity provider"
          subheadline="Quick tip"
        >
          <ol className="ScimOverview-steps">
            <li>Create a bearer token on the Tokens page.</li>
            <li>
              In Okta or Microsoft Entra, enter the base URL below as the SCIM
              connector or tenant URL, and the token as the secret.
            </li>
            <li>
              Assign users and push groups, then map groups to roles on the
              Groups page.
            </li>
          </ol>
        </Callout>

        <Card headline="SCIM endpoint">
          <Stack spacing={Spacing.L}>
            <CopyField
              label="Base URL"
              value={baseUrl}
              explanationText="Built from the address of this administration. Identity providers need the site's public HTTPS address."
              copyLabel="Copy base URL"
              dataTestId="scim-base-url"
            />
            <div data-testid="scim-mode">
              <TextWithLabel
                label="Mode"
                value={
                  groupsEnabled
                    ? `${modeLabel}: users and groups; group membership grants mapped roles. Change it on the Settings page.`
                    : `${modeLabel}: users only; groups are disabled. Change it on the Settings page.`
                }
              />
            </div>
          </Stack>
        </Card>

        <div className="ScimOverview-cards" data-testid="scim-counts">
          <InfoCard
            caption="Managed users"
            tooltip="Administration users created or adopted by the identity provider."
            text={managedUsers.toLocaleString()}
            details="Provisioned through SCIM"
          />
          <InfoCard
            caption="Groups"
            tooltip="Groups the identity provider pushed."
            text={groups.toLocaleString()}
            details={
              groupsEnabled
                ? "Pushed by the identity provider"
                : "Groups are disabled"
            }
          />
          <InfoCard
            caption="Unmapped groups"
            tooltip="Groups that are not mapped to a role grant nothing to their members."
            text={unmappedGroups.toLocaleString()}
            details={
              unmappedGroups > 0
                ? "Map them on the Groups page"
                : "Every group grants a role"
            }
          />
          <InfoCard
            caption="Active tokens"
            tooltip="Tokens that are not revoked or expired."
            text={activeTokens.toLocaleString()}
            details={
              activeTokens > 0
                ? "Can call the SCIM endpoint"
                : "Create one on the Tokens page"
            }
          />
        </div>

        <Card headline="Last request">
          <div data-testid="scim-last-request">
            {lastRequestTime === null ? (
              <TextWithLabel
                label="No requests yet"
                value="Requests appear here and on the Activity page once an identity provider connects."
              />
            ) : (
              <TextWithLabel
                label={lastRequestTime}
                value={lastRequestSummary ?? ""}
              />
            )}
          </div>
        </Card>
      </Stack>
    </div>
  );
};

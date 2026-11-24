// Existing DancingGoat roles (CI repository, cms.role). A SCIM group named like a role's code name is
// mapped to it when pushed. Display names are what the Users listing shows.
export const roles = {
  articleReviewer: {
    codeName: "DancingGoat.ArticleReviewer",
    displayName: "Article reviewer",
    option: "Article reviewer (DancingGoat.ArticleReviewer)",
  },
  storeManager: {
    codeName: "DancingGoat.StoreManager",
    displayName: "Store manager",
    option: "Store manager (DancingGoat.StoreManager)",
  },
} as const;

// Groups the tests push under a role code name (no test prefix possible), removed by setup when left over
export const roleGroupNames: string[] = Object.values(roles).map(
  (r) => r.codeName,
);

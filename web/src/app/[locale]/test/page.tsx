import type { Metadata } from "next";
import { getTranslations } from "next-intl/server";
import TestHubClient from "./TestHubClient";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  const t = await getTranslations({ locale, namespace: "tests" });
  return {
    title: t("hubMeta"),
    description: t("hubMetaDesc"),
  };
}

export default async function TestHubPage({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  const lang = locale === "vi" ? "vi" : "en";
  return <TestHubClient lang={lang} />;
}

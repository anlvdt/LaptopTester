import type { Metadata } from "next";
import { buildTestMetadata } from "@/lib/seo/testMetadata";
import NetworkTestClient from "./NetworkTestClient";
import TestPageJsonLd from "@/components/seo/TestPageJsonLd";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  return buildTestMetadata(locale, "network");
}

export default async function Page({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  return (
    <>
      <TestPageJsonLd locale={locale} testKey="network" />
      <NetworkTestClient />
    </>
  );
}

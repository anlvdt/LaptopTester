import type { Metadata } from "next";
import { buildTestMetadata } from "@/lib/seo/testMetadata";
import BatteryTestClient from "./BatteryTestClient";
import TestPageJsonLd from "@/components/seo/TestPageJsonLd";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  return buildTestMetadata(locale, "battery");
}

export default async function Page({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  return (
    <>
      <TestPageJsonLd locale={locale} testKey="battery" />
      <BatteryTestClient />
    </>
  );
}

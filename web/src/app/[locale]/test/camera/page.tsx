import type { Metadata } from "next";
import { buildTestMetadata } from "@/lib/seo/testMetadata";
import CameraTestClient from "./CameraTestClient";
import TestPageJsonLd from "@/components/seo/TestPageJsonLd";

export async function generateMetadata({
  params,
}: {
  params: Promise<{ locale: string }>;
}): Promise<Metadata> {
  const { locale } = await params;
  return buildTestMetadata(locale, "camera");
}

export default async function Page({
  params,
}: {
  params: Promise<{ locale: string }>;
}) {
  const { locale } = await params;
  return (
    <>
      <TestPageJsonLd locale={locale} testKey="camera" />
      <CameraTestClient />
    </>
  );
}
